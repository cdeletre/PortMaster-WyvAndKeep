#!/bin/bash

XDG_DATA_HOME=${XDG_DATA_HOME:-$HOME/.local/share}

if [ -d "/opt/system/Tools/PortMaster/" ]; then
  controlfolder="/opt/system/Tools/PortMaster"
elif [ -d "/opt/tools/PortMaster/" ]; then
  controlfolder="/opt/tools/PortMaster"
elif [ -d "$XDG_DATA_HOME/PortMaster/" ]; then
  controlfolder="$XDG_DATA_HOME/PortMaster"
else
  controlfolder="/roms/ports/PortMaster"
fi

source $controlfolder/control.txt
[ -f "${controlfolder}/mod_${CFW_NAME}.txt" ] && source "${controlfolder}/mod_${CFW_NAME}.txt"
get_controls

GAMEDIR="/$directory/ports/wyvandkeep"
SEVENZIP="$GAMEDIR/tools/7za.${DEVICE_ARCH}"

cd "$GAMEDIR"

> "$GAMEDIR/log.txt" && exec > >(tee "$GAMEDIR/log.txt") 2>&1

# First launch: install the game from the Humble Linux installer
if [ ! -f "$GAMEDIR/gamedata/WyvAndKeep.exe" ]; then
  PACKAGE=""
  for f in "$GAMEDIR"/*[Ww]yv*[Kk]eep*bin; do
    [ -f "$f" ] && "$SEVENZIP" l "$f" 2>/dev/null | grep -q "data/WyvAndKeep.exe" && PACKAGE="$f" && break
  done
  if [ -z "$PACKAGE" ]; then
    pm_show_error "Copy wyvandkeep-06152015-bin from Humble Bundle to ports/wyvandkeep/, or WyvAndKeep.exe and the Content folder from the Steam Linux version to ports/wyvandkeep/gamedata/, then launch the game again." --title "Game files missing" --type warning
    exit 1
  fi
  pm_message "Installing game data, this can take a minute..." --title "Please wait"
  rm -rf "$GAMEDIR/tmp"
  if ! "$SEVENZIP" x -y -o"$GAMEDIR/tmp" "$PACKAGE" "data/WyvAndKeep.exe" "data/Content" > /dev/null; then
    rm -rf "$GAMEDIR/tmp"
    pm_show_error "Could not extract $(basename "$PACKAGE"). Check that there is enough free space, then launch again." --title "Installation failed"
    exit 1
  fi
  cp -r "$GAMEDIR/tmp/data/." "$GAMEDIR/gamedata/" && rm -rf "$GAMEDIR/tmp" && rm -f "$PACKAGE"
fi

# The Steam version ships extra files (its own .NET libraries break PortMaster's Mono runtime): keep only the game
find "$GAMEDIR/gamedata" -mindepth 1 -maxdepth 1 ! -name Content ! -name WyvAndKeep.exe ! -name WyvAndKeep.exe.orig ! -name '.*' -exec rm -rf {} \;

# Mono runtime
monodir="$HOME/mono"
mono_runtime="mono-6.12.0.122-aarch64"
monofile="$controlfolder/libs/${mono_runtime}.squashfs"
if [ ! -f "$monofile" ]; then
  if [ ! -f "$controlfolder/harbourmaster" ]; then
    pm_show_error "This port requires the latest PortMaster to run, please go to https://portmaster.games/ for more info." --title "PortMaster update needed"
    exit 1
  fi
  $ESUDO $controlfolder/harbourmaster --quiet --no-check runtime_check "${mono_runtime}.squashfs"
fi
$ESUDO mkdir -p "$monodir"
$ESUDO umount "$monofile" || true
$ESUDO mount "$monofile" "$monodir"

mkdir -p "$GAMEDIR/savedata"
bind_directories "$XDG_DATA_HOME/WyvAndKeep" "$GAMEDIR/savedata"

# The game starts windowed by default
[ -f "$GAMEDIR/savedata/settings.cfg" ] || echo "fullscreen=y" > "$GAMEDIR/savedata/settings.cfg"

export PATH="$monodir/bin:$PATH"
export MONO_PATH="$GAMEDIR/dlls"
export LD_LIBRARY_PATH="$GAMEDIR/libs.${DEVICE_ARCH}:$LD_LIBRARY_PATH"
export SDL_GAMECONTROLLERCONFIG="$sdl_controllerconfig"

# Adds "Full Screen (Stretch)" to the video options
WKPATCH_VERSION=1
if [ "$(cat "$GAMEDIR/gamedata/.wkpatched" 2> /dev/null)" != "$WKPATCH_VERSION" ]; then
  mono "$GAMEDIR/tools/wkpatch.exe" "$GAMEDIR/gamedata/WyvAndKeep.exe" && echo "$WKPATCH_VERSION" > "$GAMEDIR/gamedata/.wkpatched"
fi

# Narrower than 16:9: show the 320x240 board as 4:3 at a whole-number scale, no stretch
export FNA_PORTMASTER_PRESENT=fit
export FNA_PORTMASTER_PRESENT_FILE="$GAMEDIR/savedata/present.cfg"
if [ $((DISPLAY_WIDTH * 9)) -lt $((DISPLAY_HEIGHT * 16)) ]; then
  board_h=$((DISPLAY_WIDTH * 3 / 4 < DISPLAY_HEIGHT ? DISPLAY_WIDTH * 3 / 4 : DISPLAY_HEIGHT))
  scale=$(((board_h + 239) / 240))
  export FNA_PORTMASTER_DISPLAY_MODE="$((320 * scale + 1))x$((240 * scale))"
fi

$GPTOKEYB2 "mono" > /dev/null 2>&1 &

pm_platform_helper "$monodir/bin/mono"

cd "$GAMEDIR/gamedata"
mono WyvAndKeep.exe

pm_finish
