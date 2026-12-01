## Notes

Thanks to [A Jolly Corpse](https://store.steampowered.com/app/263960/) for creating this game, a puzzle platformer where you swap between two treasure hunters with different abilities to get through each trap-filled room.

You need your own copy of the game, from Humble Bundle or Steam:

- **[Humble Bundle](https://www.humblebundle.com/store/wyv-and-keep-the-temple-of-the-lost-idol)**: copy the Linux installer `wyvandkeep-06152015-bin` to `ports/wyvandkeep/`. The game is installed on first launch and the installer file is then deleted.
- **[Steam](https://store.steampowered.com/app/263960/)**: copy `WyvAndKeep.exe` and the `Content` folder of the Linux version to `ports/wyvandkeep/gamedata/`.
  - On Linux, they are in the game's folder (Steam > right-click the game > Manage > Browse local files).
  - On Windows or macOS, open the Steam console (enter `steam://open/console` in a web browser) and run `download_depot 263960 263971 5481910378063456960`. When Steam shows `Depot download complete`, the files are in `steamapps/content/app_263960/depot_263971/` in the Steam folder.

On screens narrower than 16:9 (4:3, 1:1) the game is shown in 4:3 at a whole-number scale with black borders. Choose `Full Screen (Stretch)` in the video options to fill the screen instead.

Connect a second controller (USB or Bluetooth) to play local co-op with 2 players.

## Controls

| Button | Action |
|--|--|
| D-Pad / Left Stick | Move |
| A | Jump |
| B / X | Action |
| Y / L1 / R1 | Swap |
| Start | Pause |

## Compile

The port runs the game's own `WyvAndKeep.exe` on PortMaster's Mono runtime with FNA 22.03 and its native libraries. The changes to FNA and FNA3D add the 4:3 display mode and the fit/stretch option, and `wkpatch` adds the `Full Screen (Stretch)` entry to the player's copy of the game on first launch. Built on Ubuntu 20.04 aarch64.

### 1. Build tools and Mono 6.12

Mono 6.12 matches PortMaster's runtime (Mono.Cecil 0.11.1, used by `wkpatch`).

```bash
sudo apt-get install -y build-essential cmake git gnupg ca-certificates
sudo gpg --homedir /tmp --no-default-keyring --keyring /usr/share/keyrings/mono-official-archive-keyring.gpg --keyserver hkp://keyserver.ubuntu.com:80 --recv-keys 3FA7E0328081BFF6A14DA29AA6A19B38D3D831EF
echo "deb [signed-by=/usr/share/keyrings/mono-official-archive-keyring.gpg] https://download.mono-project.com/repo/ubuntu stable-focal main" | sudo tee /etc/apt/sources.list.d/mono-official-stable.list
sudo apt-get update
sudo apt-get install -y mono-devel
```

### 2. SDL2 2.32.0 headers

Ubuntu 20.04's SDL2 is 2.0.10; the native libraries are built against a current SDL2 and use the device's own SDL2 at run time.

```bash
git clone --branch release-2.32.0 https://github.com/libsdl-org/SDL.git
cd SDL
cmake -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build -j4
sudo cmake --install build
cd ..
```

### 3. FNA 22.03 (`dlls/FNA.dll`)

```bash
git clone --recursive --branch 22.03 https://github.com/FNA-XNA/FNA.git
cd FNA
git apply ../patches/fna-22.03-portmaster.patch
make release
cd ..
```

### 4. FNA3D 22.03 (`libs.aarch64/libFNA3D.so.0`)

```bash
git clone --recursive --branch 22.03 https://github.com/FNA-XNA/FNA3D.git
cd FNA3D
git apply ../patches/fna3d-22.03-portmaster.patch
cmake -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build -j4
strip -o libFNA3D.so.0 build/libFNA3D.so.0.22.03
cd ..
```

### 5. FAudio 22.03 (`libs.aarch64/libFAudio.so.0`)

```bash
git clone --branch 22.03 https://github.com/FNA-XNA/FAudio.git
cd FAudio
cmake -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build -j4
strip -o libFAudio.so.0 build/libFAudio.so.0.22.03
cd ..
```

### 6. wkpatch (`tools/wkpatch.exe`)

```bash
mcs -optimize -r:/usr/lib/mono/gac/Mono.Cecil/0.11.1.0__0738eb9f132ed756/Mono.Cecil.dll -out:wkpatch.exe patches/wkpatch/wkpatch.cs
```

### 7. 7za (`tools/7za.aarch64`)

Unpacks the game's MojoSetup installer (BusyBox `unzip` can't). Taken from Ubuntu 20.04's p7zip-full 16.02.

```bash
apt-get download p7zip-full
dpkg -x p7zip-full_*.deb p7zip
cp p7zip/usr/lib/p7zip/7za 7za.aarch64
```
