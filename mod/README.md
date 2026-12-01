# Mod assembly

`TrackpadCameraControl.Rewrite` — the part of the mod that touches the game, over the core library (`src/TrackpadCameraControl.Core`) and the gesture library (`src/TrackpadCameraControl.Gestures`). It builds only with the game installed; unit-tested code lives in the core library.

## Layout

| Folder   | Role                                              |
| -------- | ------------------------------------------------- |
| `Ui/`    | Options binding and the Debug panel window        |
| `Apply/` | Cities adapters and `GameInternals`               |
| `Host/`  | IUserMod, GameWiring, Patcher, loaded-twice alert |
| `Dev/`   | Dev-build tools and the in-game test runner       |

No AppKit P/Invoke here — capture lives in `TrackpadCameraControl.Gestures`.
