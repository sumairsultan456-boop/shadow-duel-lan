# Shadow Duel: LAN — 100% Mobile-Only Build & Play Guide

Build the playable Android multiplayer APK **entirely from your Android phone** using **Termux** + **GitHub Actions (GameCI)**. No PC or Unity Editor installation required.

---

## What Is Included
- **Unity Project**: `ProjectCypher_Unity/` (Unity `2022.3.20f1`, ~2.4 MB total)
- **License Workflow**: `.github/workflows/activate.yml` (`Unity - Activate License`)
- **APK Build Workflow**: `.github/workflows/build-android.yml` (`Build - Android APK`)
- **Package Name**: `com.cypher.shadowduel.lan` (`ARM64 + ARMv7`, IL2CPP, Android API 24+)

---

## Step 1: Create a GitHub Repository (Phone Browser)
1. Sign in to [github.com](https://github.com) on your phone browser.
2. Create a **New repository** (e.g., `shadow-duel-lan`) — **Private** or **Public**. Leave it empty (do not add README/.gitignore).
3. Create a **GitHub Personal Access Token** (to push from Termux):
   - Go to **GitHub -> Settings -> Developer settings -> Personal access tokens -> Tokens (classic) -> Generate new token (classic)**
   - Check **`repo`** and **`workflow`** (important! `workflow` permission is required to push `.github/workflows/*.yml`).
   - Copy the `ghp_...` token immediately.

---

## Step 2: Push the Project from Termux (Android)
Install **Termux** (from F-Droid or GitHub Releases — avoid outdated Play Store builds), then run:

```bash
# 1. Grant storage access and install git
termux-setup-storage
pkg update -y && pkg install -y git

# 2. Go to the project folder
cd /storage/emulated/0/ProjectCypher_Unity_FINALsf2

# 3. Allow git on shared Android storage and initialize
git config --global --add safe.directory /storage/emulated/0/ProjectCypher_Unity_FINALsf2
git init -b main
git config user.name "YourName"
git config user.email "your@email.com"

# 4. Stage and commit everything (backup folder & temp files are ignored by .gitignore)
git add .
git commit -m "Shadow Duel LAN multiplayer + GameCI Android workflows"

# 5. Push to your GitHub repo (replace USERNAME and REPO)
git remote add origin https://github.com/USERNAME/REPO.git
git push -u origin main
```
When Git asks:
- **Username**: your GitHub username
- **Password**: paste your `ghp_...` Personal Access Token

---

## Step 3: Get Your Unity License (`UNITY_LICENSE`) on Mobile
1. Open your GitHub repo in your phone browser -> tap **Actions** -> **Unity - Activate License**.
2. Tap **Run workflow** -> **Run workflow**.
3. Wait ~1-2 minutes until it turns green, tap the run, scroll to **Artifacts**, and download **`Unity_Activation_File`**.
4. Extract the zip on your phone to get **`Unity_v2022.3.20f1.alf`**.
5. Open **[https://license.unity3d.com/manual](https://license.unity3d.com/manual)** in your phone browser and sign in with your free Unity ID account.
6. Upload **`Unity_v2022.3.20f1.alf`** and tap **Next**.
7. Select **Unity Personal Edition** -> **"I don't use Unity in a professional capacity"** -> **Next**:
   - *Important Note*: Unity sometimes hides the Personal radio option (`display: none`) on that webpage. On mobile, you can reveal it in 1 tap:
     - Install/open **Kiwi Browser** (supports Chrome DevTools) OR in your browser bookmark a page and edit its URL to:
       ```text
       javascript:document.querySelectorAll('.option-personal,[style*="display: none"],[style*="display:none"]').forEach(e=>e.style.display='block');void(0);
       ```
     - While on the license selection page, tap the address bar, type the bookmark name, and tap it — the **Unity Personal Edition** button will appear immediately.
8. Download **`Unity_v2022.3.20f1.ulf`**.
9. In Termux, copy its exact contents cleanly (no extra spaces/line breaks):
   ```bash
   cat ~/storage/downloads/Unity_v*.ulf
   ```
   Copy the entire XML output (starts with `<?xml` and ends with `</root>`).
10. In your GitHub repo: **Settings -> Secrets and variables -> Actions -> New repository secret**:
    - **Name**: `UNITY_LICENSE`
    - **Value**: paste the `.ulf` XML contents -> **Add secret**.

*(Alternative for Pro/Plus/Student users: instead of `UNITY_LICENSE`, add three secrets: `UNITY_SERIAL`, `UNITY_EMAIL`, `UNITY_PASSWORD`.)*

---

## Step 4: Build the Android APK in the Cloud
1. Go to GitHub repo -> **Actions** -> **Build - Android APK**.
2. Tap **Run workflow** -> **Run workflow**.
3. Wait ~15-25 minutes for the green checkmark (repeat builds are much faster because `Library` is cached).
4. Open the completed run -> scroll to **Artifacts** -> download **`ShadowDuel-LAN-APK`**.
5. Unzip it to get **`ProjectCypher_ShadowDuel_LAN.apk`**.

---

## Step 5: Install & Play LAN Multiplayer on 2 Android Phones
1. Install **`ProjectCypher_ShadowDuel_LAN.apk`** on **Phone A** and **Phone B** (enable *"Install unknown apps"* when prompted).
2. Connect **both phones to the same Wi-Fi network** (or turn on Mobile Hotspot on Phone A and connect Phone B to it — **zero internet data needed**).
3. On **Phone A (Host)**:
   - Tap **HOST LAN MATCH (DEVICE A)**.
   - Pick your weapon (`Unarmed`, `Katana`, or `Nunchaku`) and tap **MARK READY**.
4. On **Phone B (Guest)**:
   - Tap **JOIN LAN MATCH (DEVICE B)**.
   - Your Host appears automatically in **DISCOVERED LAN HOSTS** (UDP port `47777`) — tap **JOIN**!
   - *(If router AP isolation blocks broadcast, enter Phone A's IP shown in the lobby under **DIRECT IP FALLBACK** and tap **CONNECT**).*
   - Pick your weapon and tap **MARK READY**.
5. Tap **START DUEL NOW** on Phone A and fight!
