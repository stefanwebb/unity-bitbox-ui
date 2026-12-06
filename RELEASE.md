### Fixed
- Dialogs no longer show an empty line under short messages. The Dialog prefab's Min Lines is now 1
  (it was 2), so it and everything built on it (the Notice prefab and the Dialog Styles sample's
  variants) fit one-line messages exactly. The RPG Text Box keeps its 3-line minimum, like a classic
  RPG text box. Scenes that override Min Lines on these prefabs keep their own value.
