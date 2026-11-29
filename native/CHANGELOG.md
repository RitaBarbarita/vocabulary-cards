# Changelog

## 1.4.0 — 2026-11-29

### Added

- **Links between words and cards** in Text and Note blocks. Matching works across word forms (for example, *tends* → *tend*, *put it off* → *put off*). After editing, the app asks which matches to link; nothing is linked unless selected, and declined matches are not offered again in that block. Clicking a linked word opens its card. Links can be removed, and deleting a card turns its linked word back into plain text.
- **Highlights:** five light colours (blue, green, violet, red and yellow) in block editors. Combine them with bold, italic and underline. Red also adds a red underline. Highlights are saved and appear in PNG exports.
- **Arrow styles:** solid, dashed or dotted line, thickness from 1 to 4 px, and colour for each arrow. Existing arrows keep their appearance.
- **Table block:** edit cells, add or delete rows and columns, resize columns by dragging, set a header row, format cells, apply highlights and link words to cards.
- **Mind map block:** create a centre with nested branches; add, move, recolour and delete nodes; link nodes to cards. The map scales with the block.
- **Your own pictures** on boards and cards: add from a file, clipboard (Ctrl+V) or drag and drop. Pictures are reduced to 512 px and stored beside the data with a relative path. The original file is not changed, and metadata such as GPS is not copied. Missing files appear as placeholders.
- **Pixel icons** for blocks and boards: 29 icons in 8 groups, with colour and size options (16, 32 or 48 px).
- **Database → Export database (.zip)** and **Import database (.zip)**, including both picture folders. Import verifies the archive and backs up current data first.
- **Automatic backup before upgrade** to `NativeData\Backups\before-1.4`, verified with SHA-256.
- The board list can be widened by dragging its right edge (140–600 px); the width is remembered.

### Changed

- **Add → Picture...** opens the file dialog directly. The Picture block editor contains the picture, **Change picture...**, a title and a caption. **Picture from a card...** appears in the Add menu only if a card on the board has a picture.
- Saving a board reports failures in a message box instead of only the status line; the board stays open with its changes.
- `boards.json` is now format version 4. It is written only when a board is saved.

### Fixed

- Submenus in context menus now open. This also fixes **Move to** in the board list, which has been broken since 1.3.8.

### Compatibility

- Data from 1.3.x opens unchanged.
- Version 1.3.8 and older cannot open a `boards.json` containing Table or Mind map blocks; the file is not damaged. Older versions ignore highlights, links, icons and arrow styles, and remove them if they save the board.

## 1.3 — 2026-10-23

- Preserved years, integers and decimals in example sentences by splitting only on line breaks.
- Made translations black in opened cards and PNG output.
- Preserved list position and loaded pages after viewing, cancelling edits and saving; preserved table scrolling, selection and sorting after editing.
- Embedded attached images in exported PNG files.
- Opened images at original resolution with one click, with fit-to-window and 100% controls.
- Combined section and topic tags into a single horizontal wrapping row.
- Passed 124 isolated checks covering functionality, interface behavior, the fixes, installation compatibility and shortcuts.

## 1.2 — 2026-10-19

- Streamlined the card editor around direct entry of words, translations, examples and dialogues.
- Simplified installation to a single Install action.
- Retained existing cards, attachments, categories and learning progress during updates.
- Refreshed the source package, documentation, screenshots and regression checks.
