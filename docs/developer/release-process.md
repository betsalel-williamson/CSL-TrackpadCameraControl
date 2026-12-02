# Release process

**Audience:** Maintainers shipping the Trackpad Camera Control DLL for beta playtests and Workshop.

## Version sources

| Surface                                | Value                                              | When                                   |
| -------------------------------------- | -------------------------------------------------- | -------------------------------------- |
| Options / Content Manager title        | `package.json` semver (`BuildInfo.ProductVersion`) | Always                                 |
| Debug panel title (default)            | Same product semver                                | Default / release builds               |
| `FileVersion` / `InformationalVersion` | Same semver                                        | Release and dev                        |
| `AssemblyVersion`                      | `Major.Minor.*` (wildcard build/revision)          | Always — Cities auto-reload during dev |

Product semver bumps ride the Changesets flow on `main`. CI only opens the version PR; the tag, the GitHub Release and its zip are made on a maintainer's Mac, because the mod needs the game to build ([Release package](#release-package)).

## Dev vs release build identity

MSBuild property `DevBuildIdentity` (default **false** — player-facing semver only):

| `DevBuildIdentity` | Debug panel title                              | Debug footer (UTC/local build time) |
| ------------------ | ---------------------------------------------- | ----------------------------------- |
| `false` (default)  | Product semver only                            | Hidden                              |
| `true` (dev)       | Assembly identity `Major.Minor.Build.Revision` | Shown                               |

Local reload QA:

```bash
./scripts/install-mod-local.sh --dev
# or
dotnet build mod/TrackpadCameraControl.Rewrite.csproj -p:DevBuildIdentity=true
```

Options and Content Manager always show semver only — never assembly wildcard identity.

## Deploy path

```bash
./scripts/install-mod-local.sh
```

Deploy folder: `Mods/TrackpadCameraControl` (last install wins).

## Steam Workshop Update (same item)

Do **not** Share a second item. Update [Workshop item 3796575080](https://steamcommunity.com/sharedfiles/filedetails/?id=3796575080).

Patching `steamapps/workshop/content/…` only changes what the game loads locally. It does **not** upload to Steam. Content Manager can show **1.0.2** while the Workshop page stays on the old build until Update commits.

### Missing **Update** button

Workshop rows often hide Update (known CS1 issue). Steam launch option (exact spelling):

```text
--refreshWorkshop
```

Restart Cities, confirm **Update** on the Workshop row, finish the upload, then **remove** the launch option.

Local `Addons/Mods/TrackpadCameraControl` shows **Share** (unpublished local). Do **not** Share that — it can create a duplicate Workshop item. Move/delete the local Mods folder before updating.

### Staging layout

```text
WorkshopStagingArea/<guid>/
  PreviewImage.png          ← beside Content/ (thumbnail)
  Content/
    TrackpadCameraControl.dll
    TrackpadCameraControl.Core.dll
    TrackpadCameraControl.Gestures.dll
    CitiesHarmony.API.dll
```

`PreviewImage.png` must **not** live inside `Content/`.

### Steps

1. Quit Cities. Build the release package (`scripts/package-release.sh`) if `dist/` does not hold this version's zip.
2. Keep `Addons/Mods/TrackpadCameraControl` **absent** so only the Workshop row appears: move it aside if it is there. A local row offers **Share**, and Share creates a second Workshop item.
3. Start Cities with the Steam launch option `--refreshWorkshop` and open Content Manager → Mods. **Update** is the same button as Share, beside Options on the Workshop row. The game shows it only once Steam's details for the item have arrived and the signed-in Steam account is the item's author, so it can be missing for a while after the list opens; reopen Content Manager if it does not appear.
4. Click **Update**. The game creates a staging folder under `WorkshopStagingArea/` with a name of its own choosing and copies the current Workshop files into it.
5. `./scripts/stage-workshop-update.sh`. It finds the newest staging folder, backs up what the game put there under `_backups/`, and fills it with the release: from the release zip when there is no local Mods copy.
6. Fill the dialog **before** pressing Update: it sends whatever its three boxes hold, and they can open holding the item's ID. Title from `Steam/title.txt`, description from `Steam/update-dialog-description.txt` (one line; the box keeps no line breaks), change note from `Steam/change-note.txt`.
7. Click **Update** and wait for **Committing changes**.
8. On the item's Steam page: paste `Steam/workshop-page-description.txt` (already in Steam's markup) as the description, and set the tags from `Steam/tags.txt`.

## Release package

`scripts/package-release.sh` builds the release (non-dev) mod and writes `dist/TrackpadCameraControl-<version>.zip`:

| In the zip               | What it is                                                                                                                                 |
| ------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------ |
| `TrackpadCameraControl/` | The mod: the three DLLs, `CitiesHarmony.API.dll` and the preview image (Workshop `Content/`)                                               |
| `Steam/`                 | Title, the one-line description for the Update dialog, the page description in Steam's markup, change note and tags, and the preview image |
| `Guide/`                 | The player guide as Markdown with its pictures                                                                                             |
| `RELEASE-NOTES.md`       | What's new in this version and the known issues, as players read it                                                                        |

`scripts/release-texts.mjs` writes the text files from [Workshop storefront](./workshop-storefront.md) and the player guide's What's new page (`docs/client/whats-new.md`). It fails when any of them is not for the version in `package.json`, so a stale description cannot ship.

The release is published from a maintainer's Mac, on the released commit of `main`. CI publishes nothing.

```bash
scripts/package-release.sh
```

```bash
scripts/publish-release.sh
```

`scripts/publish-release.sh` creates the tag and the GitHub Release with the zip attached, the mod's name as the title and `RELEASE-NOTES.md` as the notes, so the release page reads as the player guide's What's new page does. It refuses to run with uncommitted changes, with changesets still pending, from a checkout that differs from `main`, or with a zip older than `package.json`. Run again for a version already released, it replaces that release's zip, title and notes.

`scripts/install-release.sh` puts a release into the game's Mods folder for the Workshop Update, moving whatever was there to `TrackpadCameraControl-backups` beside the Mods folder. With no argument it downloads the latest release; give it a tag, or the path of a zip built locally.

## Pre-ship checklist

1. Land user-facing work on `main` with a `.changeset/*.md` when the product version should bump.
2. Bump the version: merge the **`chore: version packages`** PR the workflow opens, or run `npm run version-packages` in the release's own pull request.
3. On `main` at that commit: `scripts/package-release.sh`, then `scripts/publish-release.sh` (tag, GitHub Release, zip).
4. `dotnet test TrackpadCameraControl.sln` green (PR **Validate** check).
5. `npm run docs` PASS.
6. Default install (no `--dev`) — Options/Debug show product semver only.
7. [In-game parity checklist](./in-game-parity-checklist.md) tier C signed off.
8. Known issues on the player guide's What's new page are current; they go into the release notes.
9. Update the Workshop item from the release zip ([Steam Workshop Update](#steam-workshop-update-same-item)).

## Related

- [Logging](./logging.md)
- [Local MVP install](./local-mvp-install.md)
