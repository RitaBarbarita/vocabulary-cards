using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Vocab
{
    // Reader for old Excel 97-2003 (.xls) files: values of the first worksheet only, no formatting.
    // An .xls file is an OLE compound file (a small FAT file system); the "Workbook" stream inside
    // it is a sequence of BIFF8 records.
    public static class Biff
    {
        private const uint CompoundSignature = 0xE011CFD0;
        private const uint LastRegularSector = 0xFFFFFFF9; // larger values are free / end-of-chain markers
        private const int HeaderDifatEntries = 109;
        private const int DirectoryEntrySize = 128;
        private const byte RootStorage = 5;

        private const int RecordEof = 0x000A;
        private const int RecordFilePass = 0x002F;
        private const int RecordContinue = 0x003C;
        private const int RecordBoundSheet = 0x0085;
        private const int RecordSst = 0x00FC;
        private const int RecordLabelSst = 0x00FD;
        private const int RecordNumber = 0x0203;
        private const int RecordRk = 0x027E;
        private const int RecordMulRk = 0x00BD;
        private const int RecordLabel = 0x0204;
        private const int RecordBoolErr = 0x0205;
        private const int RecordFormula = 0x0006;

        public static List<List<string>> Read(string file)
        {
            byte[] workbook = ReadWorkbookStream(File.ReadAllBytes(file));
            var strings = new List<string>();
            int firstSheet = ReadGlobals(workbook, strings);
            return ReadSheet(workbook, firstSheet, strings);
        }

        private static uint U32(byte[] data, int offset)
        {
            return BitConverter.ToUInt32(data, offset);
        }

        private static ushort U16(byte[] data, int offset)
        {
            return BitConverter.ToUInt16(data, offset);
        }

        // ---- compound file ----

        private static byte[] ReadWorkbookStream(byte[] doc)
        {
            if (doc.Length < 512 || U32(doc, 0) != CompoundSignature)
                throw new InvalidDataException("This is not an Excel .xls workbook.");

            int sectorSize = 1 << U16(doc, 30);
            int miniSectorSize = 1 << U16(doc, 32);
            if (sectorSize != 512 && sectorSize != 4096)
                throw new InvalidDataException("Invalid workbook sectors.");

            Func<uint, byte[]> sector = n =>
            {
                long offset = (n + 1) * sectorSize; // sector 0 follows the 512-byte header
                if (offset < sectorSize || offset + sectorSize > doc.Length)
                    throw new InvalidDataException("Invalid workbook allocation.");
                var bytes = new byte[sectorSize];
                Buffer.BlockCopy(doc, (int)offset, bytes, 0, sectorSize);
                return bytes;
            };

            uint[] fat = ReadFat(doc, sectorSize, sector);
            byte[] directory = ReadChain(U32(doc, 48), fat, sector);

            uint workbookStart = 0, rootStart = 0;
            long workbookSize = 0;
            for (int entry = 0; entry + DirectoryEntrySize <= directory.Length; entry += DirectoryEntrySize)
            {
                int nameBytes = U16(directory, entry + 64);
                string name = nameBytes >= 2 && nameBytes <= 64 ? Encoding.Unicode.GetString(directory, entry, nameBytes - 2) : "";
                if (directory[entry + 66] == RootStorage)
                    rootStart = U32(directory, entry + 116);
                if (name == "Workbook" || name == "Book")
                {
                    workbookStart = U32(directory, entry + 116);
                    workbookSize = BitConverter.ToInt64(directory, entry + 120);
                }
            }
            if (workbookSize <= 0 || workbookSize > int.MaxValue)
                throw new InvalidDataException("The workbook stream is missing.");

            byte[] stream;
            if (workbookSize < U32(doc, 56))
            {
                // Small streams live in the "mini stream", stored inside the root entry's own stream.
                byte[] miniFatBytes = ReadChain(U32(doc, 60), fat, sector);
                uint[] miniFat = Enumerable.Range(0, miniFatBytes.Length / 4).Select(i => U32(miniFatBytes, i * 4)).ToArray();
                byte[] miniStream = ReadChain(rootStart, fat, sector);
                stream = ReadChain(workbookStart, miniFat, n =>
                {
                    long offset = n * miniSectorSize;
                    if (offset + miniSectorSize > miniStream.Length)
                        throw new InvalidDataException("Invalid small workbook stream.");
                    var bytes = new byte[miniSectorSize];
                    Buffer.BlockCopy(miniStream, (int)offset, bytes, 0, miniSectorSize);
                    return bytes;
                });
            }
            else
            {
                stream = ReadChain(workbookStart, fat, sector);
            }
            Array.Resize(ref stream, (int)workbookSize);
            return stream;
        }

        // The FAT is spread over sectors listed in the DIFAT: 109 entries in the header, the rest in a chain.
        private static uint[] ReadFat(byte[] doc, int sectorSize, Func<uint, byte[]> sector)
        {
            var fatSectors = new List<uint>();
            for (int i = 0; i < HeaderDifatEntries; i++)
            {
                uint n = U32(doc, 76 + i * 4);
                if (n <= LastRegularSector)
                    fatSectors.Add(n);
            }

            uint next = U32(doc, 68);
            uint difatCount = U32(doc, 72);
            for (uint i = 0; i < difatCount && next <= LastRegularSector; i++)
            {
                byte[] difat = sector(next);
                for (int offset = 0; offset < sectorSize - 4; offset += 4)
                {
                    if (U32(difat, offset) <= LastRegularSector)
                        fatSectors.Add(U32(difat, offset));
                }
                next = U32(difat, sectorSize - 4);
            }

            return fatSectors.SelectMany(n =>
            {
                byte[] bytes = sector(n);
                return Enumerable.Range(0, sectorSize / 4).Select(i => U32(bytes, i * 4));
            }).ToArray();
        }

        private static byte[] ReadChain(uint start, uint[] map, Func<uint, byte[]> read)
        {
            var seen = new HashSet<uint>();
            using (var result = new MemoryStream())
            {
                for (uint n = start; n <= LastRegularSector; n = map[n])
                {
                    if (n >= map.Length || !seen.Add(n))
                        throw new InvalidDataException("Invalid workbook stream.");
                    byte[] bytes = read(n);
                    result.Write(bytes, 0, bytes.Length);
                }
                return result.ToArray();
            }
        }

        // ---- BIFF8 records ----

        // Collects the shared strings and returns the stream offset of the first worksheet.
        private static int ReadGlobals(byte[] data, List<string> strings)
        {
            int firstSheet = -1;
            int position = 0;
            while (position + 4 <= data.Length)
            {
                int type = U16(data, position);
                int length = U16(data, position + 2);
                int body = position + 4;
                if (body + length > data.Length)
                    break;

                if (type == RecordFilePass)
                    throw new InvalidDataException("Password-protected workbooks cannot be imported.");

                // BOUNDSHEET: stream offset, visibility, type (0 = worksheet).
                if (type == RecordBoundSheet && firstSheet < 0 && length >= 8 && data[body + 5] == 0)
                    firstSheet = (int)U32(data, body);

                if (type == RecordSst)
                {
                    // The string table continues in CONTINUE records that follow it.
                    var chunks = new List<byte[]> { data.Skip(body).Take(length).ToArray() };
                    int next = body + length;
                    while (next + 4 <= data.Length && U16(data, next) == RecordContinue)
                    {
                        int chunkLength = U16(data, next + 2);
                        chunks.Add(data.Skip(next + 4).Take(chunkLength).ToArray());
                        next += 4 + chunkLength;
                    }

                    var reader = new SstReader(chunks);
                    reader.Dword(); // total references
                    uint unique = reader.Dword();
                    if (unique > 1000000)
                        throw new InvalidDataException("Too many workbook strings.");
                    for (uint i = 0; i < unique; i++)
                        strings.Add(reader.String());
                    position = next;
                }
                else
                {
                    position = body + length;
                }
            }
            if (firstSheet < 0)
                throw new InvalidDataException("The first worksheet was not found.");
            return firstSheet;
        }

        private static List<List<string>> ReadSheet(byte[] data, int start, List<string> strings)
        {
            var cells = new Dictionary<int, Dictionary<int, string>>();
            Action<int, int, string> set = (row, column, value) =>
            {
                if (row > 1000000 || column > 16384)
                    throw new InvalidDataException("Worksheet too large.");
                if (!cells.ContainsKey(row))
                    cells[row] = new Dictionary<int, string>();
                cells[row][column] = value;
            };

            int position = start;
            while (position + 4 <= data.Length)
            {
                int type = U16(data, position);
                int length = U16(data, position + 2);
                int body = position + 4;
                if (body + length > data.Length || type == RecordEof)
                    break;

                if (length >= 6)
                {
                    int row = U16(data, body);
                    int column = U16(data, body + 2);
                    // body + 4 is the cell format index; values start at body + 6.
                    switch (type)
                    {
                        case RecordLabelSst:
                            if (length >= 10)
                            {
                                int index = (int)U32(data, body + 6);
                                set(row, column, index >= 0 && index < strings.Count ? strings[index] : "");
                            }
                            break;
                        case RecordNumber:
                            if (length >= 14)
                                set(row, column, Number(BitConverter.ToDouble(data, body + 6)));
                            break;
                        case RecordRk:
                            if (length >= 10)
                                set(row, column, Rk(U32(data, body + 6)));
                            break;
                        case RecordMulRk:
                            if (length >= 12)
                            {
                                // Several RK cells in a row: (format, value) pairs, then the last column index.
                                int lastColumn = U16(data, body + length - 2);
                                for (int c = column; c <= lastColumn && body + 4 + (c - column) * 6 + 6 <= body + length - 2; c++)
                                    set(row, c, Rk(U32(data, body + 6 + (c - column) * 6)));
                            }
                            break;
                        case RecordLabel:
                            if (length >= 9)
                            {
                                int count = U16(data, body + 6);
                                bool wide = (data[body + 8] & 1) != 0;
                                int bytes = count * (wide ? 2 : 1);
                                if (body + 9 + bytes <= body + length)
                                    set(row, column, (wide ? Encoding.Unicode : Encoding.GetEncoding(1252)).GetString(data, body + 9, bytes));
                            }
                            break;
                        case RecordBoolErr:
                            if (length >= 8)
                            {
                                bool isError = data[body + 7] != 0;
                                set(row, column, isError ? "" : (data[body + 6] == 0 ? "false" : "true"));
                            }
                            break;
                        case RecordFormula:
                            // Only numeric results; 0xFFFF marks a string/bool/error result.
                            if (length >= 14 && U16(data, body + 12) != ushort.MaxValue)
                                set(row, column, Number(BitConverter.ToDouble(data, body + 6)));
                            break;
                    }
                }
                position = body + length;
            }

            return cells
                .OrderBy(p => p.Key)
                .Select(p => Enumerable.Range(0, p.Value.Keys.Max() + 1)
                    .Select(i => p.Value.ContainsKey(i) ? p.Value[i] : "")
                    .ToList())
                .Where(r => r.Any(v => v.Length > 0))
                .ToList();
        }

        private static string Number(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        // RK: a compressed number. Bit 1 = 30-bit integer, else the top 30 bits of a double; bit 0 = divide by 100.
        private static string Rk(uint value)
        {
            double number = (value & 2) != 0
                ? (int)value >> 2
                : BitConverter.Int64BitsToDouble((long)((ulong)(value & 0xFFFFFFFC) << 32));
            if ((value & 1) != 0)
                number /= 100;
            return Number(number);
        }

        // Reads the shared string table, whose strings may be split across CONTINUE records.
        private sealed class SstReader
        {
            private readonly List<byte[]> chunks;
            private int chunk;
            private int position;

            public SstReader(List<byte[]> data)
            {
                chunks = data;
            }

            private byte Byte()
            {
                while (chunk < chunks.Count && position >= chunks[chunk].Length)
                {
                    chunk++;
                    position = 0;
                }
                if (chunk >= chunks.Count)
                    throw new InvalidDataException("Incomplete Excel strings.");
                return chunks[chunk][position++];
            }

            private ushort Word()
            {
                return (ushort)(Byte() | (Byte() << 8));
            }

            public uint Dword()
            {
                return (uint)(Word() | (Word() << 16));
            }

            public string String()
            {
                int length = Word();
                byte flags = Byte();
                int formattingRuns = (flags & 8) != 0 ? Word() : 0;
                uint extendedSize = (flags & 4) != 0 ? Dword() : 0;
                bool wide = (flags & 1) != 0;

                var text = new StringBuilder();
                for (int i = 0; i < length; i++)
                {
                    // When a string continues in the next record, that record starts with a new flags byte.
                    if (position >= chunks[chunk].Length)
                    {
                        chunk++;
                        position = 0;
                        wide = (Byte() & 1) != 0;
                    }
                    text.Append((char)(wide ? Word() : Byte()));
                }
                for (int i = 0; i < formattingRuns * 4; i++)
                    Byte();
                for (uint i = 0; i < extendedSize; i++)
                    Byte();
                return text.ToString();
            }
        }
    }
}
