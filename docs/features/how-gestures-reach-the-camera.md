# How gestures reach the camera

## Purpose

An explanation, start to finish, of how two fingers moving on a trackpad become a camera move in the game, on macOS and on Windows, and why the code that does it is split into layers. It is written for someone new to modding or to operating-system input: no earlier shard is assumed. The rules each backend must keep are in [platform backends](./platform-backends.md); this shard explains the reasons behind them.

## The problem

Cities: Skylines reads a mouse and a keyboard. It has no idea what a pinch is. The operating system does: it watches the fingers on the trackpad and works out "this is a scroll", "this is a pinch". That working-out is called **gesture recognition**, and it is hard to do well. It has to ignore a resting palm, tell a pinch from two fingers drifting, and feel the same on every trackpad.

So the mod does not recognise gestures. It **listens** to the recognition the operating system has already done, translates what it hears into one common description, and moves the camera. Every design choice below follows from that.

## The journey in one picture

```mermaid
flowchart TB
  subgraph system [Your hands and the operating system]
    direction LR
    fingers[Fingers on the trackpad] --> os[The system recognises the gesture]
  end
  subgraph library [Gesture library]
    direction LR
    native[Native layer listens] --> mapping[Mapping turns it into plain numbers]
    mapping --> conditioning[Conditioning decides what to pass on]
    conditioning --> queue[Queue of gesture frames]
  end
  subgraph modSide [The mod]
    direction LR
    policy[Policy picks the camera move] --> apply[Apply moves the game camera]
  end
  system --> library
  library --> modSide
```

Read it row by row. The middle row is the [gesture library](../glossary/gesture-library.md): it knows nothing about the game. The bottom row is the mod: it knows nothing about the operating system. The queue of gesture frames is the only thing that crosses from one to the other.

## The common description: a gesture frame

A **gesture frame** is one small record that says what the fingers did since the last record:

| Field        | Meaning                                                                    |
| ------------ | -------------------------------------------------------------------------- |
| Phase        | Began, changed, ended or cancelled                                         |
| Finger count | How many fingers are in the gesture (two while it runs, none when it ends) |
| Movement     | How far the fingers moved sideways and up or down                          |
| Pinch        | How much the fingers spread or closed, as a fraction of their spread       |
| Rotate       | How far the fingers turned, in degrees, counter-clockwise positive         |
| Modifiers    | Which modifier keys were held                                              |

A frame says nothing about cameras. "The fingers moved 12 right" is a fact about fingers; whether that means [pan](../glossary/pan.md) or [orbit](../glossary/orbit.md) is decided later, by the mod. Because both platforms produce the same record, everything after the queue is written once and shared.

## macOS: listening to AppKit

AppKit is the macOS framework every windowed app is built on. It delivers input to an app as **events**. For a trackpad it delivers gesture events it has already recognised: a scroll, a magnify (pinch), a rotate.

The mod asks AppKit for a **local event monitor**: a function AppKit calls with a copy of each matching event before the app sees it. The monitor reads the event and hands it back unchanged, so the game still receives everything it would have.

```mermaid
sequenceDiagram
  participant Pad as Trackpad
  participant AppKit
  participant Monitor as Mod's event monitor
  participant Game
  Pad->>AppKit: finger contacts
  AppKit->>AppKit: recognise scroll, magnify or rotate
  AppKit->>Monitor: copy of the event
  Monitor->>Monitor: map to a gesture frame, add to the queue
  Monitor-->>AppKit: the same event, untouched
  AppKit->>Game: the event
```

What the mod reads from each event:

- **Scroll:** the scrolling deltas. AppKit marks trackpad scrolling as having **precise** deltas; a mouse wheel does not have them. The mod maps only precise scrolling, which is how a real mouse wheel keeps its normal behaviour in the game.
- **Magnify:** the amount to add to the magnification.
- **Rotate:** the rotation, in degrees.
- **Phase:** whether the gesture began, changed or ended. After a flick, AppKit keeps sending scroll events on its own while the content coasts (the momentum phase); the mod passes those on as ordinary movement, so the camera coasts too.

AppKit does three things here that matter later: it decides which gesture the fingers are making, it ignores the tiny movements of resting or lifting fingers, and it delivers a smooth stream of small events many times a second. On macOS the mod gets all three for free.

## Windows: two listeners

Windows does recognise touchpad gestures, but it hands them to an old-style desktop program (which the game is) in the crudest form available. Three facts, each checked on a real touchpad while building this, shape the whole Windows design:

| What you might expect                                    | What actually happens                                                                                               |
| -------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| Gesture messages (`WM_GESTURE`) for pan, zoom and rotate | None arrive for a touchpad. They are for touchscreens.                                                              |
| Pointer messages with each finger's position             | None arrive for a touchpad.                                                                                         |
| Something for a two-finger scroll and a pinch            | A plain window gets mouse-wheel messages for the scroll and Ctrl + wheel for the pinch. Nothing at all for a twist. |

Wheel messages would be a poor source: they cannot be told apart from a real mouse wheel, pinch arrives in coarse steps, and there is no twist. Windows offers something better for each half of the problem.

### Pan and pinch: Direct Manipulation

Direct Manipulation is the Windows component that turns touch and touchpad contacts into smooth pan and zoom. An app gives it a **viewport**, an imaginary sheet of content. When fingers land on a Precision Touchpad, Windows sends the window one message asking "who takes this contact?". If the app answers by handing the contact to its viewport, Direct Manipulation does the recognising and reports how the content should move: an offset for pan and a scale for pinch, including the coasting after a flick.

The mod's viewport has no content. It exists only so Windows will report the offset and scale, which the mod turns into frames. Once the mod takes the contact, Windows stops sending the wheel messages for that gesture, so the game's own wheel zoom does not fight it.

```mermaid
sequenceDiagram
  participant Pad as Precision Touchpad
  participant Win as Windows
  participant Hook as Mod's window hook
  participant DM as Direct Manipulation
  participant Game
  Pad->>Win: finger contacts
  Win->>Hook: who takes this touchpad contact?
  Hook->>DM: this viewport does
  loop once per rendered frame
    Hook->>DM: what has happened?
    DM-->>Hook: status, pan offset, zoom scale
  end
  Hook->>Game: every other message, untouched
```

Direct Manipulation supports panning and zooming only. It has no rotation.

### Twist: contacts handed to Windows' recogniser

No Windows gesture message reports a touchpad twist. Windows does have a recogniser that understands rotation, called Interaction Context. It is the same machinery touchscreen apps use, and it recognises a manipulation from finger positions. It only needs to be given the fingers.

So for twist the mod does two things:

1. It asks Windows for the touchpad's **raw input**: the reports the device itself sends, before any recognition. Each report lists the fingers and where they are. The mod reads the positions using the description every touchpad publishes about its own reports.
2. It passes those positions to Interaction Context, which reports how far the fingers have turned.

The mod still recognises nothing. It moves finger positions from one part of Windows to another, because Windows does not connect the two itself for a desktop program.

```mermaid
flowchart LR
  pad[Precision Touchpad] --> raw[Raw input: where each finger is]
  raw --> reader[Contact reader]
  reader --> recogniser[Windows' manipulation recogniser]
  recogniser --> turn[How far the fingers turned]
  pad --> dm[Direct Manipulation]
  dm --> panzoom[Pan offset and zoom scale]
  turn --> mapper[Windows mapper]
  panzoom --> mapper
  mapper --> frames[Gesture frames]
```

## Why Windows needs conditioning and macOS does not

Compare what each system hands over:

|                      | macOS (AppKit)                          | Windows                                                                               |
| -------------------- | --------------------------------------- | ------------------------------------------------------------------------------------- |
| Which gesture is it? | AppKit decides before it sends anything | Pan and pinch are decided; scale and rotation arrive together from the first movement |
| Resting fingers      | Not reported                            | Reported, wobbling by a fraction of a pixel                                           |
| Fingers lifting      | Not reported                            | A shift of a pixel or two as they leave                                               |
| How often            | Many small events a second              | A few large steps a second                                                            |

Passed straight to the camera, the Windows stream makes it twitch while fingers rest, jump when they lift, move in visible steps, and turn while zooming. **Conditioning** is the layer that does for Windows what AppKit does internally:

- **Rest.** From rest, a pan starts only once the fingers have clearly moved. Movement short of that fades away, so wobble never adds up to a start. One pixel of pan is a visible step of the camera, which is why this matters.
- **Lift.** A pan that starts small is held for a moment. If the fingers keep going it is passed on; if they lift instead, it is dropped.
- **Smoothing.** Movement is not passed on in the large steps it arrives in. Each rendered frame releases a share of what is still owed, so the camera glides through a step. Nothing is lost: whatever is left is released when the gesture ends.
- **Pinch or twist.** Fingers turn a little in any pinch and spread a little in any twist. Whichever becomes clear first and outweighs the other owns the gesture until the fingers lift.

Conditioning works on plain numbers and names no operating system. A future Linux backend would reuse it unchanged.

## The layers, and why

```mermaid
flowchart TB
  subgraph library [Gesture library: knows nothing about the game]
    direction TB
    subgraph nativeLayer [Native: one folder per system]
      apple[Apple: AppKit monitor]
      windows[Windows: hook, Direct Manipulation, contacts, recogniser]
    end
    mapping[Mapping: system values to plain deltas]
    conditioning[Conditioning: rest, lift, smoothing, pinch or twist]
    source[Source: connects them, queues frames]
  end
  subgraph modSurface [Mod: knows nothing about the system]
    policy[Policy]
    apply[Apply]
  end
  apple --> mapping
  windows --> mapping
  mapping --> conditioning
  conditioning --> source
  source -- gesture frames --> policy
  policy --> apply
```

| Layer        | May                                | May not                        | Why it is separate                                                     |
| ------------ | ---------------------------------- | ------------------------------ | ---------------------------------------------------------------------- |
| Native       | Call the operating system          | Decide anything about gestures | It is the only code that cannot run, or be tested, on the other system |
| Mapping      | Turn reported values into deltas   | Call the operating system      | So its arithmetic can be unit-tested anywhere                          |
| Conditioning | Decide what is passed on, and when | Name a platform                | So it is written once and reused                                       |
| Source       | Connect the three and queue frames | Hold gesture logic of its own  | So there is one obvious place where a platform is assembled            |

Three reasons the split is worth the extra files:

1. **One download serves every system.** The same files ship to macOS, Windows and Linux players. Code written for one system must never run on another, and must never be needed just to load. Keeping every call into the operating system in its own platform folder makes that easy to check. A lint in the build fails if such a call appears anywhere else.
2. **Most of it can be tested without the game.** Native code can only be exercised on its own system, in the running game, by hand. Mapping and conditioning are ordinary arithmetic, so they have unit tests that run in seconds on any machine. The less code sits in the native layer, the less depends on hand testing.
3. **A new system is one new folder.** Adding Linux means writing a native layer and a mapper. Policy, Apply, settings and conditioning stay as they are.

One place, in the mod's core library, asks which system the game is running on. It creates that system's source, each in its own function, so the other system's code is never touched. On a system with no source, the mod tells the player and offers to switch itself off.

## Threads and timing

Two parts of the game run at once, on different **threads**:

- The **window thread** receives input from the operating system and draws each frame.
- The **simulation thread** advances the city, and is where the mod moves the camera.

Gesture frames are produced on the window thread and used on the simulation thread. The queue between them is the hand-over point, and it is locked for the instant a frame is added or taken, so the two threads never read a half-written frame.

```mermaid
sequenceDiagram
  participant Window as Window thread
  participant Queue as Frame queue
  participant Sim as Simulation thread
  Window->>Queue: add frames as gestures arrive
  Sim->>Queue: take the frames waiting
  Sim->>Sim: Policy, then Apply to the camera
```

On Windows the mod asks Direct Manipulation for news **once per rendered frame**. The first version used a Windows timer, which seemed natural and was wrong: Windows serves timers only when a window has nothing else waiting, and during a gesture a window always has something waiting. Updates arrived about twenty times a second and the camera stepped. Asking once per frame is steady, and matches how often the picture can change anyway.

## Performance

A mod runs inside the game, so anything it wastes is taken from the frame rate.

| Concern                                   | What the mod does                                                                                                                           |
| ----------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------- |
| Work when no one is touching the trackpad | None. On macOS no events arrive. On Windows collection stops shortly after a gesture ends and starts again at the next contact.             |
| A burst of input                          | The queue holds a fixed number of frames and drops the rest; each simulation tick takes a bounded number. A flood can never stall the game. |
| Cost per frame of a gesture               | A handful of calls into the system and some arithmetic. No searching, no allocation that grows with the gesture's length.                   |
| The game's own input                      | Every event and message is handed on untouched, except the touchpad reports the mod itself asked Windows to send.                           |
| A failure in the system's API             | Caught where it happens and logged once. The mod carries on with no gestures, and the game keeps running.                                   |
| Diagnostics                               | The per-gesture trace exists only in development builds.                                                                                    |

## Different devices

| Difference                                                 | How it is handled                                                                                                                                                                                                                                                                                       |
| ---------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Trackpads of different sizes and resolutions (Windows)     | Each touchpad publishes the size of its surface and the range of its coordinates. The contact reader converts positions to millimetres before the recogniser sees them, so a twist is the same angle on a small pad and a large one. A pad that does not state its size is assumed to be a typical one. |
| A mouse wheel alongside a trackpad                         | macOS marks trackpad scrolling as precise, and only that is mapped. On Windows the mod only ever takes contacts that Windows identifies as a touchpad. A real wheel stays with the game.                                                                                                                |
| Modifier keys with different names                         | The same physical key is Option on a Mac keyboard and Alt on a Windows one. Labels follow the system.                                                                                                                                                                                                   |
| A touchpad that is not a Precision Touchpad (Windows)      | Windows should offer no contact to take and send no raw touchpad reports, so the mod receives nothing and the game behaves as if the mod were off. Not yet tried on such a device.                                                                                                                      |
| A Mac's built-in trackpad inside a Windows virtual machine | The virtual machine presents it to Windows as a mouse, so Windows has no touchpad to recognise gestures from. Known issue; see [platform backends](./platform-backends.md).                                                                                                                             |
| The user's own touchpad settings                           | Recognition is the system's, so its settings for scrolling direction and sensitivity apply.                                                                                                                                                                                                             |

## What to keep in mind

- The numbers in conditioning (how far counts as a start, how big a share each frame releases, when a twist is clear) were set by feel on one touchpad. They are the first thing to revisit if a device feels wrong.
- Microsoft's documentation says a library should not register for raw input, because the registration belongs to the whole program. The mod does it from inside the game because nothing else offers the touchpad's contacts. If the game, or another mod, ever asked for the same reports, the two would compete.
- Windows capture cannot be exercised by automated tests. The in-game scenarios inject frames after the queue, so they prove Policy and Apply, not the native layer. Native changes are checked by hand in the Windows game.

## Sources

macOS:

- Apple, _addLocalMonitorForEvents(matching:handler:)_: <https://developer.apple.com/documentation/appkit/nsevent/addlocalmonitorforevents(matching:handler:)>
- Apple, _scrollingDeltaX_: <https://developer.apple.com/documentation/appkit/nsevent/scrollingdeltax>
- Apple, _hasPreciseScrollingDeltas_: <https://developer.apple.com/documentation/appkit/nsevent/hasprecisescrollingdeltas>
- Apple, _magnification_: <https://developer.apple.com/documentation/appkit/nsevent/magnification>
- Apple, _momentumPhase_: <https://developer.apple.com/documentation/appkit/nsevent/momentumphase>
- Apple, _Cocoa Event Handling Guide: Handling Trackpad Events_ (archived, 2016; covers the magnify, rotate and swipe gestures): <https://developer.apple.com/library/archive/documentation/Cocoa/Conceptual/EventOverview/HandlingTouchEvents/HandlingTouchEvents.html>

Windows, pan and pinch:

- Microsoft, _DM_POINTERHITTEST message_: <https://learn.microsoft.com/en-us/windows/win32/inputmsg/dm-pointerhittest>
- Microsoft, _Processing input with Direct Manipulation_ (archived): <https://learn.microsoft.com/previous-versions/windows/desktop/directmanipulation/directmanipulation-processing-input-with-directmanipulation>
- Microsoft, _IDirectManipulationViewport::SetContact_: <https://learn.microsoft.com/en-us/windows/win32/api/directmanipulation/nf-directmanipulation-idirectmanipulationviewport-setcontact>
- Microsoft, _DIRECTMANIPULATION_CONFIGURATION_ (translation and scaling; no rotation): <https://learn.microsoft.com/en-us/windows/win32/api/directmanipulation/ne-directmanipulation-directmanipulation_configuration>
- Microsoft, _IDirectManipulationContent::GetContentTransform_: <https://learn.microsoft.com/en-us/windows/win32/api/directmanipulation/nf-directmanipulation-idirectmanipulationcontent-getcontenttransform>
- Microsoft, _IDirectManipulationUpdateManager::Update_: <https://learn.microsoft.com/en-us/windows/win32/api/directmanipulation/nf-directmanipulation-idirectmanipulationupdatemanager-update>

Windows, twist:

- Microsoft, _Raw Input_: <https://learn.microsoft.com/en-us/windows/win32/inputdev/raw-input>
- Microsoft, _RegisterRawInputDevices_ (includes the note about libraries): <https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerrawinputdevices>
- Microsoft, _Windows Precision Touchpad Collection_ (what a touchpad's reports contain): <https://learn.microsoft.com/en-us/windows-hardware/design/component-guidelines/touchpad-windows-precision-touchpad-collection>
- Microsoft, _HidP_GetUsageValue_: <https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidpi/nf-hidpi-hidp_getusagevalue>
- Microsoft, _Interaction Context_ reference: <https://learn.microsoft.com/en-us/windows/win32/api/_input_intcontext/>
- Microsoft, _ProcessPointerFramesInteractionContext_: <https://learn.microsoft.com/en-us/windows/win32/api/interactioncontext/nf-interactioncontext-processpointerframesinteractioncontext>
- Microsoft, _MANIPULATION_TRANSFORM_ (rotation as a change in radians): <https://learn.microsoft.com/en-us/windows/win32/api/interactioncontext/ns-interactioncontext-manipulation_transform>

Windows, what a touchpad does and does not deliver:

- Microsoft, _WM_GESTURE message_: <https://learn.microsoft.com/en-us/windows/win32/wintouch/wm-gesture>
- Microsoft, _POINTER_INPUT_TYPE_ (the touchpad pointer type): <https://learn.microsoft.com/en-us/windows/win32/api/winuser/ne-winuser-tagpointer_input_type>
- Microsoft, _Touchpad interactions_ (the touchpad gestures Windows defines; no rotate): <https://learn.microsoft.com/en-us/windows/apps/develop/input/touchpad-interactions>

Windows, the window hook and timing:

- Microsoft, _SetWindowLongPtrW_ (standing in front of a window's procedure): <https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowlongptrw>
- Microsoft, _Using Window Procedures_: <https://learn.microsoft.com/en-us/windows/win32/winmsg/using-window-procedures>
- Microsoft, _WM_TIMER message_ (a low-priority message, posted only when nothing more important is waiting): <https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-timer>

The table of what a plain window receives from a touchpad, and the statement that no pointer or gesture messages arrive, are not stated in that documentation. They were observed by logging the messages a test window received from a Precision Touchpad on Windows 11.
