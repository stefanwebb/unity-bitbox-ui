---
name: major-release
description: Use when releasing a new major version of the Bitbox UI Unity package (breaking changes) to GitHub
---

# Major Release

Releases a new **major** version: increments the first digit of the semver and resets minor and patch to 0 (e.g. `1.4.1` → `2.0.0`).

The package lives in `Packages/com.stefanwebb.bitbox-ui/`; the repository root is the Unity project
used to develop it. Paths below are from the repository root.

## Steps

### 1. Determine next version

Read `Packages/com.stefanwebb.bitbox-ui/package.json` for `"version": "X.Y.Z"`. Next version is
`(X+1).0.0`. Find the previous release tag with `git describe --tags --abbrev=0` (if there is none, this is
the first release).

### 2. Check the package is ready

- **It compiles:** with the Editor open, `unity recompile --project-path "$PWD"` reports no errors or
  warnings.
- **Samples are synced:** the working copies in `Assets/Samples/Bitbox UI/<folder>/` match the
  package's `Samples~`. Copy them with their `.meta` files and check:
  ```bash
  S="Assets/Samples/Bitbox UI/$(ls "Assets/Samples/Bitbox UI" | grep -v '\.meta$')"
  rsync -a --delete "$S/" Packages/com.stefanwebb.bitbox-ui/Samples~/ && diff -rq "$S" Packages/com.stefanwebb.bitbox-ui/Samples~
  ```
- **Docs are current:** `docs/` (Mintlify), both READMEs and `Packages/com.stefanwebb.bitbox-ui/Agents/SKILL.md`
  describe anything new or changed.

### 3. Update the version

Edit `Packages/com.stefanwebb.bitbox-ui/package.json`: set `"version": "(X+1).0.0"`. This is the only
place the version lives, apart from the "Written for Bitbox UI X.Y.Z" line in
`Packages/com.stefanwebb.bitbox-ui/Agents/SKILL.md`: update that too. Do **not** touch the `"unity"`
field (minimum Editor version) unless the release genuinely raises it.

### 4. Update CHANGELOG.md

In `Packages/com.stefanwebb.bitbox-ui/CHANGELOG.md`, add a section for the new version above the
previous one, in the existing [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) style:

```markdown
## [(X+1).0.0] - YYYY-MM-DD

### Breaking changes
...

### Added
...

### Changed (if applicable)
...
```

Summarise the commits since the previous tag:

```bash
git log vX.Y.Z..HEAD --oneline
```

Call out anything that affects people using the package: changes to public APIs (`PixelDialog`,
`PixelTypewriter`, `PixelFollow`, `PixelCanvas`, `PixelBox`, `PixelModal`…), renamed or removed
serialized fields (saved scenes and prefabs lose those values), changes to the prefabs or their GUIDs,
renamed menu items, new dependencies in `package.json`, a raised minimum Unity version, added or
removed fonts (update `Third-Party Notices.txt`), and changes to the samples.

### 5. Update RELEASE.md

Replace the entire contents of `RELEASE.md` (repository root) with only the body of the new changelog
entry (the sections under the new version heading). **No top-level header**: start directly with
`### Breaking changes` or equivalent. This file is the GitHub release notes.

### 6. Commit, tag, push

```bash
git add Packages/com.stefanwebb.bitbox-ui/package.json Packages/com.stefanwebb.bitbox-ui/CHANGELOG.md \
        Packages/com.stefanwebb.bitbox-ui/Agents/SKILL.md RELEASE.md
git commit -m "Release v(X+1).0.0: <one-line summary>"
git tag -a v(X+1).0.0 HEAD -m "<same one-line summary>"
git push origin main --follow-tags
```

Add any sample, docs or other files from step 2 to the same commit. The tag **must point to HEAD** and
must match `package.json`'s `version` exactly: Unity Package Manager resolves `#vX.Y.Z` git URLs by
tag, and a mismatch between the tag and `package.json` confuses Package Manager's version display.

### 7. Confirm the GitHub release

Pushing the tag triggers `.github/workflows/release.yml`, which checks that the tag matches the
package's `version` and creates the GitHub release with `RELEASE.md` as the notes. The git tag *is*
the release for git installs.

```bash
gh release view v(X+1).0.0
```

If the workflow failed (e.g. tag/version mismatch), fix the cause and re-tag rather than creating the
release by hand.

### 8. Asset Store (ask first)

The Asset Store copy is updated separately; see `AssetStore/README.md`. With the Editor open, validate
and export (`AssetStore/source/ast_validate.cs`, then `ast_export.cs`). Uploading to the draft
(`ast_upload.cs`) and submitting for review publish the package, so **ask the user before uploading**.

## What users get

Git installs upgrade with a tagged URL in Package Manager (**+ ▸ Install package from git URL…**):

```
https://github.com/stefanwebb/unity-bitbox-ui.git?path=/Packages/com.stefanwebb.bitbox-ui#v(X+1).0.0
```

Asset Store buyers get the new version in Package Manager (*My Assets*) once Unity approves it.
