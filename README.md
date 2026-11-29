# Vocabulary Database

A Windows desktop app for collecting words and phrases and studying them: a card database, flashcards and study boards. Classic Windows look; works offline and requires no account.

Current version: **1.4.0** — see the [changelog](./native/CHANGELOG.md).

## Requirements

- Windows 10 or 11
- .NET Framework 4.8 (included with Windows 10 version 1903 and later)

## Installation

1. Download [Vocabulary-Database-Setup-1.4.0.exe](https://github.com/RitaBarbarita/vocabulary-cards/raw/refs/heads/main/Vocabulary-Database-Setup-1.4.0.exe) from the repository.
2. Run the installer. It installs to `%LOCALAPPDATA%\Programs\Vocabulary Database` and does not require administrator rights. An existing `English Vocab DB` folder from an older version is reused.
3. Open **Vocabulary Database**.

The installer is not code-signed, so Windows SmartScreen may warn about an unknown publisher. Run it only if you downloaded it from this repository.

To update, run the installer over the old version. The previous app is moved to a `Backups` folder beside it; your cards, boards and pictures are kept. Before the first start, version 1.4.0 also makes and verifies a separate data backup.

## Where your data lives

Everything is stored locally in `%LOCALAPPDATA%\English Vocab DB\NativeData`:

| File or folder | Contents |
| --- | --- |
| `vocabulary.json` | Cards and settings |
| `boards.json` | Study boards and board folders |
| `mistakes.json` | Mistakes from board practice |
| `images\` | Pictures attached to cards |
| `board-images\` | Pictures used on boards, reduced to 512 px |
| `Backups\` | Backups made before upgrades and imports |

Each data file keeps a `.previous` copy of its last version.

## Using the app

The toolbar switches between **Cards**, **Table**, **Flashcards** and **Boards**.

### Cards and Table

- Select **Add Card** to enter a word or phrase, translation, explanation, example, synonyms, antonyms, level, status, sections and topics. Add pictures from a file, with Ctrl+V or by dropping a file into the editor.
- **Cards** shows cards one under another; **Table** displays them in a grid. Search and filter by section, topic, level, status or favourites.
- **Import Cards** reads `.xlsx`, `.xls`, `.csv`, `.tsv` and `.txt` tables.
- **Export to Excel** saves the cards as an `.xlsx` workbook. Individual cards can also be saved as PNG images.

### Flashcards

Practise cards one at a time. Filter the set by topic, section and level.

### Boards

A board is a canvas of blocks for a topic. Select **Add** to place a block, double-click a block to edit it, and right-click for its menu. **Save** or Ctrl+S saves the board; Ctrl+Z and Ctrl+Y undo and redo.

| Block | Use |
| --- | --- |
| Words | Add words from your cards |
| Text, Note | Write and format text |
| Picture | Add your own picture or one from a card |
| Dialogue | Arrange lines of a dialogue |
| Fill in the blanks, Choose the right form, Multiple choice | Make exercises for Practice mode |
| Table | Build a small editable table |
| Mind map | Arrange a centre and nested branches |

- Select **Practice** to work through board exercises; wrong answers can be added to **Mistakes**.
- **Save PNG** exports the board as an image. The answer key can be saved separately.
- Organise boards into folders: right-click in the board list and choose **Move to**. Drag the list’s right edge to widen it.
- To draw an arrow, right-click a block and choose **Draw arrow from here**, then click the destination block. Right-click an arrow to change its line style, thickness or colour.

#### Link words to cards

After you edit a Text or Note block, the app offers matching words from your cards, including inflected forms (for example, *tends* → *tend* and *put it off* → *put off*). Tick the matches you want to link. Clicking a linked word opens its card; right-click and choose **Remove link** to unlink it. You can also create links from the block menu. If a card is deleted, its linked word becomes plain text.

#### Highlights

Select text in a block editor and choose a colour beside **B / I / U**: blue, green, violet, red or yellow. Red also adds a red underline. Highlights can be combined with bold, italic and underline. Choose **×** to remove a highlight.

#### Tables and mind maps

In a Table block, type directly into cells. **Add row** or **Add column** inserts after the cell with the cursor; the Delete controls remove the current row or column. Drag a divider to resize columns. Cells support formatting, highlights and card links.

In a Mind map block, select the centre and choose **Add branch**. Select a branch and add another to create a nested branch. Drag nodes to move them, set colours, link nodes to cards or delete branches. The map scales with its block.

#### Pictures and icons

**Add → Picture...** opens the file dialog. You can also paste a picture with Ctrl+V or drop an image file onto the board. Dropping an image onto a Picture block replaces its picture. Images are reduced to 512 px and copied into `board-images`; the original file is unchanged and photo metadata, including GPS, is not copied. Missing files appear as placeholders.

Right-click a block and choose **Icon...**, or right-click the board title and choose **Board icon...**. Pick from 29 pixel icons in 8 groups, then choose a colour and size (16, 32 or 48 px).

### Back up or move your data

Choose **Database → Export database (.zip)...** to save cards, boards, mistakes and both picture folders in one archive.

Choose **Database → Import database (.zip)...** to restore an archive. The app checks it and backs up the current data to `NativeData\Backups\before-import-…` before replacing it. Pictures are added; none are deleted.

## Compatibility and recovery

Before its first start, version 1.4.0 copies the existing data to `NativeData\Backups\before-1.4` and verifies the copy with SHA-256. If verification fails, the app does not open or change the data. To restore manually, close the app and copy the files from that backup folder into `NativeData`.

Version 1.3.x data opens unchanged. Version 1.3.8 and older cannot open a `boards.json` containing Table or Mind map blocks; the file remains intact. Older versions ignore highlights, links, icons and arrow styles and remove them if the board is saved there. Update every app installation that uses the same data folder.

If saving a board fails, a message explains why and the board stays open with your changes.

## Screenshots

The existing screenshots show the card interface from version 1.3; they do not include the new board blocks in version 1.4.0.

<table>
<tr>
<td width="50%"><strong>Cards and filters</strong><br><img src="screenshots/01-cards.png" alt="Vocabulary Database cards and filters"></td>
<td width="50%"><strong>Card details</strong><br><img src="screenshots/02-details.png" alt="Vocabulary Database card details"></td>
</tr>
<tr>
<td width="50%"><strong>Card editor</strong><br><img src="screenshots/03-editor.png" alt="Vocabulary Database card editor"></td>
<td width="50%"><strong>Flashcards</strong><br><img src="screenshots/05-flashcards.png" alt="Vocabulary Database flashcard practice"></td>
</tr>
</table>

## Contact

Questions, feedback or bug reports: [systemfolder.dev@gmail.com](mailto:systemfolder.dev@gmail.com).
