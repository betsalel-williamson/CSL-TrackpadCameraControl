#!/usr/bin/env -S python3 -u
"""Layer-import lint for stack boundaries (ADR 0006 / under-the-hood).

Fails when:
  - src/TrackpadCameraControl.Gestures references ICities, Colossal, HarmonyLib, or CSL Feel/Maps+ product types
  - native calls (DllImport) in the gesture library sit outside Apple/ or Windows/, a mapper
    or conditioning class makes one, or one platform's folder calls the other's libraries
  - mod/ or the core library contains AppKit / Multitouch / Windows P/Invoke
  - anything but HostPlatform asks which system this is, anything but a platform class
    (MacPlatform, WindowsPlatform) names that system's types, or code branches on the
    platform object instead of calling a member of it
  - src/TrackpadCameraControl.Core references a game namespace (UnityEngine, ICities,
    ColossalFramework, Harmony) or AppKit P/Invoke — it must build and test without the game
  - a mod/Policy, mod/Apply or mod/Feel file that is not a named game adapter does the same
"""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

LIBRARY_FORBIDDEN = re.compile(
    r"\b(ICities|ColossalFramework|HarmonyLib|CitiesHarmony|FeelCatalog|FeelEditor|"
    r"FeelProfiles|MapsPlusSeed|StyleBindingResolver|CameraApplicator|FeelMath|"
    r"ModSettings|OptionsHost|DebugHost)\b"
)

MOD_APPKIT = re.compile(
    r'DllImport\s*\(\s*["\'].*(?:AppKit|Multitouch|libobjc)',
    re.IGNORECASE,
)

PURE_DIR_FORBIDDEN_USING = re.compile(
    r"^\s*using\s+(UnityEngine|ICities|HarmonyLib|CitiesHarmony|ColossalFramework)\b",
    re.MULTILINE,
)

CORE_FORBIDDEN = re.compile(
    r"^\s*using\s+(UnityEngine|ICities|HarmonyLib|CitiesHarmony|ColossalFramework)\b"
    r"|\b(UnityEngine|ColossalFramework|HarmonyLib)\.",
    re.MULTILINE,
)

WINDOWS_NATIVE = re.compile(
    r'DllImport\s*\(\s*["\'](?:user32|ole32|hid|ninput|kernel32)(?:\.dll)?["\']',
    re.IGNORECASE,
)

MAC_NATIVE = re.compile(
    r'DllImport\s*\(\s*(?:["\'].*(?:AppKit|libobjc|libSystem|IOKit|CoreFoundation)|LibObjC|LibSystem|AppKitPath)',
    re.IGNORECASE,
)

PLATFORM_SOURCE = re.compile(r"\bnew\s+(AppleGestureSource|WindowsGestureSource)\b")

PLATFORM_CHECK = re.compile(r"\b(PlatformID|OSVersion)\b")

# Core files allowed to name the system: HostPlatform, which chooses the platform object, and
# the QA report, which prints the OS version.
PLATFORM_CHECK_ALLOWED = {"HostPlatform.cs", "QaSystemInfo.cs"}

# A platform's own types are named only by its platform class; everything else asks
# HostPlatform.Current to do the thing.
APPLE_TYPE = re.compile(r"\bApple[A-Z]\w*")
WINDOWS_TYPE = re.compile(r"\bWindows(?:Gesture|InputDevices|SystemInfo)\w*")
PLATFORM_BRANCH = re.compile(r"\b(?:is|as)\s+(?:Mac|Windows|Other)Platform\b|HostPlatform\.Is\w+")

PURE_DIR_APPKIT = re.compile(r"\b(DllImport|libobjc|/System/Library/Frameworks/AppKit)\b")


def find_repo_root(start: Path) -> Path:
    cur = start.resolve()
    for _ in range(8):
        if (cur / "package.json").exists() and (cur / "mod").is_dir():
            return cur
        if cur.parent == cur:
            break
        cur = cur.parent
    return start.resolve()


def iter_cs(root: Path):
    if not root.is_dir():
        return
    for path in root.rglob("*.cs"):
        parts = path.parts
        if "obj" in parts or "bin" in parts:
            continue
        yield path


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo-root", type=Path, default=None)
    parser.add_argument("-q", "--quiet", action="store_true")
    args = parser.parse_args()

    repo = args.repo_root or find_repo_root(Path(__file__).resolve().parent)
    failures: list[str] = []

    lib_root = repo / "src" / "TrackpadCameraControl.Gestures"
    for path in iter_cs(lib_root):
        text = path.read_text(encoding="utf-8", errors="replace")
        for m in LIBRARY_FORBIDDEN.finditer(text):
            failures.append(f"{path.relative_to(repo)}: library must not reference {m.group(1)}")

        # Three layers. Native code lives in its platform's folder and nowhere else; mappers
        # and the conditioning classes are plain code that unit tests can run anywhere.
        rel = path.relative_to(repo)
        folder = path.relative_to(lib_root).parts[0] if len(path.relative_to(lib_root).parts) > 1 else ""
        has_native = "DllImport" in text
        if has_native and folder not in ("Apple", "Windows"):
            failures.append(f"{rel}: native calls (DllImport) belong under Apple/ or Windows/")
        if has_native and path.name.endswith("Mapper.cs"):
            failures.append(f"{rel}: a mapper must not make native calls")
        if folder == "Apple" and WINDOWS_NATIVE.search(text):
            failures.append(f"{rel}: Apple/ must not call Windows libraries")
        if folder == "Windows" and MAC_NATIVE.search(text):
            failures.append(f"{rel}: Windows/ must not call macOS libraries")
        if folder == "Conditioning" and re.search(r"\b(Apple|Windows)[A-Z]\w*", text):
            failures.append(f"{rel}: conditioning must not name a platform's types")

    core_root = repo / "src" / "TrackpadCameraControl.Core"
    for path in iter_cs(core_root):
        text = path.read_text(encoding="utf-8", errors="replace")
        rel = path.relative_to(repo)
        m = CORE_FORBIDDEN.search(text)
        if m:
            failures.append(
                f"{rel}: core library must not reference the game ({m.group(0).strip()})"
            )
        if MOD_APPKIT.search(text):
            failures.append(f"{rel}: core library must not contain AppKit/Multitouch P/Invoke")
        if WINDOWS_NATIVE.search(text):
            failures.append(f"{rel}: core library must not call Windows libraries")
        if "DllImport" in text:
            failures.append(f"{rel}: core library must not make native calls (DllImport)")
        if APPLE_TYPE.search(text) and path.name != "MacPlatform.cs":
            failures.append(f"{rel}: only MacPlatform names Apple types")
        if WINDOWS_TYPE.search(text) and path.name != "WindowsPlatform.cs":
            failures.append(f"{rel}: only WindowsPlatform names Windows gesture types")
        if PLATFORM_BRANCH.search(text):
            failures.append(f"{rel}: do not branch on the platform; add a member to HostPlatform")
        if PLATFORM_CHECK.search(text) and path.name not in PLATFORM_CHECK_ALLOWED:
            failures.append(f"{rel}: only HostPlatform asks which system this is")

    mod_root = repo / "mod"
    for path in iter_cs(mod_root):
        text = path.read_text(encoding="utf-8", errors="replace")
        rel = path.relative_to(repo)
        if MOD_APPKIT.search(text) or (
            "DllImport" in text and ("AppKit" in text or "libobjc" in text)
        ):
            failures.append(f"{rel}: mod must not contain AppKit/Multitouch P/Invoke")
        if WINDOWS_NATIVE.search(text):
            failures.append(f"{rel}: mod must not call Windows libraries")
        if "DllImport" in text:
            failures.append(f"{rel}: mod must not make native calls (DllImport)")
        if PLATFORM_SOURCE.search(text) or APPLE_TYPE.search(text) or WINDOWS_TYPE.search(text):
            failures.append(f"{rel}: only a platform class names a platform's types")
        if PLATFORM_BRANCH.search(text):
            failures.append(f"{rel}: do not branch on the platform; add a member to HostPlatform")
        if PLATFORM_CHECK.search(text):
            failures.append(f"{rel}: only HostPlatform asks which system this is")

        top = path.relative_to(mod_root).parts[0] if path.relative_to(mod_root).parts else ""
        if top in ("Policy", "Apply", "Feel"):
            # Cities adapters are allowed under Apply/ when named *Adapter, Cities*, or Game*
            name = path.name
            is_adapter = "Adapter" in name or name.startswith("Cities") or name.startswith("Game")
            if top == "Apply" and is_adapter:
                continue
            if PURE_DIR_FORBIDDEN_USING.search(text) or PURE_DIR_APPKIT.search(text):
                if "using UnityEngine" in text or "using ICities" in text or "using HarmonyLib" in text:
                    failures.append(
                        f"{rel}: pure {top} file must not import Unity/ICities/Harmony/AppKit"
                    )
                elif PURE_DIR_APPKIT.search(text) and "DllImport" in text:
                    failures.append(f"{rel}: pure {top} file must not use AppKit P/Invoke")

    if not args.quiet:
        print(f"layer-import-lint: scanned {lib_root.relative_to(repo)}, {core_root.relative_to(repo)} and {mod_root.relative_to(repo)}")

    if failures:
        print(f"layer-import-lint: FAIL ({len(failures)})", file=sys.stderr)
        for f in failures:
            print(f"  - {f}", file=sys.stderr)
        return 1

    print("layer-import-lint: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
