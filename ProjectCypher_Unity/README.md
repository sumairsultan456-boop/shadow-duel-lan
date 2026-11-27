# Project Cypher — Shadow Fight 2 Android LAN Multiplayer

## 1. Engine & Build Target
- **Unity 2022.3 LTS** (`2022.3.20f1` or newer)
- **Scripting Backend:** IL2CPP (`arm64-v8a` + `armeabi-v7a`)
- **Android API:** Min API 24 (Android 7.0), Target Auto/34
- **Orientation:** Landscape (`sensorLandscape`)
- **Offline Wi-Fi Permissions (`Assets/Plugins/Android/AndroidManifest.xml`):** `INTERNET`, `ACCESS_WIFI_STATE`, `ACCESS_NETWORK_STATE`, `CHANGE_WIFI_MULTICAST_STATE`

## 2. Implemented Systems
- **Offline Wi-Fi LAN Multiplayer (`Assets/Scripts/Networking/`):**
  - `LanDiscoveryService`: Multi-interface directed subnet broadcast + global UDP `47777` host discovery (works on Wi-Fi routers and Android Portable Hotspots without internet) with direct IP fallback.
  - `LanTransport` & `NetworkMessages`: Custom binary UDP transport on port `47778` with magic header (`CYPH` v2), sequence ordering, float sanitization, 4-frame redundant input batching (loss-tolerant over Wi-Fi), `LobbyLoadout`, `StartMatch`, `ReturnToLobby`, `RematchRequest`, `HitEvent`, `Heartbeat`, and `Disconnect`.
  - `NetworkMatchController`: Authoritative `60 Hz` Host simulation, `60 Hz` snapshot sync, Guest velocity smoothing/extrapolation, Guest remote swing/jump/round audio events, auto-retrying `Hello` handshake with timeout detection, rematch, return-to-lobby weapon swap, and disconnect/reconnect recovery.
- **Authentic SF2 Combat & Movesets (`Assets/Scripts/Combat/`):**
  - `CombatSimulation`, `MoveDatabase`, `RoundManager`, `WeaponSystem`: 60 Hz deterministic simulation with Unarmed, Katana, and Nunchaku movesets calibrated to SF2 `.bin` frame counts, 7-frame input buffering, multi-hitbox combos, standing high block & crouch low block (`middle_block`), hit-stun, block-stun, hit-stop, knockdowns, get-up, best-of-3 rounds, 99s timer, Victory/Defeat states, and KO/Double-KO/Time-Over resolution.
- **Authentic SF2 Assets, Rendering & Audio (`Assets/Scripts/Import/`, `Assets/Scripts/Presentation/`):**
  - `DojoArenaLoader` & `CocosPlistParser`: Loads `SF2/locations/dojo/params.xml` + Cocos `.plist`/`.png` atlases with rotated sprite correction, `params.xml` target scaling, `#281409` border fills, and pulsing sunlit `layer_4` light beam.
  - `SilhouetteFighterRenderer`: Renders 67-node / 75-node SF2 `.bin` animations with `skeleton.xml`, `body.xml`, `head.xml`, `weapon_katana.xml`, and `weapon_nunchaku.xml` (including two-pass MacroNodes, cloth relaxation, Nunchaku 67-node hand-anchor fallback, one-shot/loop clamping, and weapon trails).
  - `CombatVfxController` & `CombatAudioController`: Pooled `hit_blade`, `block`, and `critical` sprite VFX + 21 extracted SF2 PCM WAV SFX.
- **UGUI & Mobile Touch Controls (`Assets/Scripts/UI/`):**
  - `CypherUIManager` & `TouchControlsCanvas`: Full Main Menu, LAN Lobby (auto-scan + direct IP), Loadout & Ready-Up (with SF2 weapon icons), Versus Intro, Fight HUD, 8-way D-Pad + Slash/Kick/Fist/Guard touch overlay, Pause Menu, Match Results / Rematch / Disconnect Recovery, and Audio/Haptics/Scale Settings.

## 3. Build Instructions (Unity Editor or CLI)
1. Open `ProjectCypher_Unity` in **Unity 2022.3 LTS** (with Android Build Support + IL2CPP + SDK/NDK installed).
2. In the Unity menu bar, run **Project Cypher -> 1. Configure Android Settings (IL2CPP + ARM64)**, then **Project Cypher -> 2. Build Android APK (Release)**.
   - Or via CLI:
     ```bash
     unity -batchmode -nographics -quit \
       -projectPath /path/to/ProjectCypher_Unity \
       -executeMethod ProjectCypher.EditorTools.CypherAndroidBuilder.BuildAndroidApkCli
     ```
3. Install `Builds/Android/ProjectCypher_ShadowDuel_LAN.apk` on two Android devices connected to the same Wi-Fi network (or one phone's Portable Hotspot).
4. **Device A:** Tap **HOST LAN MATCH**, choose weapon, and wait for Guest.
5. **Device B:** Tap **JOIN LAN MATCH**, select the discovered Host (or enter Host's displayed Local IP), choose weapon, tap **MARK READY**. Host taps **START DUEL NOW** (or both mark Ready) to begin!
