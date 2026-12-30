#!/bin/bash
# Plays the real scene in two copies of the project at once, so Unity can stay open here. About 80 seconds.
# Pictures end up in Screenshots.
cd "$(dirname "$0")/.."; S="$LOCALAPPDATA/Temp/rewind-test-copies"; mkdir -p "$S"
U="/c/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe"; P="$(pwd -W)"
for M in mirror mirror2; do mkdir -p "$S/$M/Logs"; cp -r Packages "$S/$M/"; done
t=$SECONDS
run(){ # mirror, filter
  M="$S/$1"; rm -rf "$M/Assets" "$M/Captures" "$M/Logs/PlayMode.xml"; cp -r "$P/Assets" "$P/ProjectSettings" "$M/"; cd "$M"
  "$U" -batchmode -projectPath "$(pwd -W)" -runTests -testPlatform PlayMode -testFilter "$2" -testResults "$(pwd -W)/Logs/PlayMode.xml" -logFile Logs/PlayMode.log 2>&1 | grep -v VBCS; echo "$1 exit ${PIPESTATUS[0]} $((SECONDS-t))s"; }
( run mirror "Rewind.Tests.GameSceneTests.Autopilot_plays_the_real_scene;Rewind.Tests.GameSceneTests.Every_kind_of_obstacle_appears_in_the_scene;Rewind.Tests.GameSceneTests.Every_cosmetic_draws;Rewind.Tests.GameSceneTests.A_damaged_save_falls_back_to_the_backup;Rewind.Tests.GameSceneTests.All_interface_text_has_glyphs;Rewind.Tests.GameSceneTests.Music_turns_around_without_reverse_playback" ) &
( run mirror2 "Rewind.Tests.GameSceneTests.Patterns_from_the_assets_play_in_the_scene;Rewind.Tests.GameSceneTests.One_finger_starts_rewinds_and_restarts;Rewind.Tests.GameSceneTests.Rapid_restarts_leave_nothing_behind;Rewind.Tests.GameSceneTests.Menus_work_with_real_touches;Rewind.Tests.GameSceneTests.Daily_pause_and_game_over_flow" ) &
wait
mkdir -p "$P/Screenshots"; cp "$S"/mirror/Captures/* "$S"/mirror2/Captures/* "$P/Screenshots/"
grep -hE "error CS|Shader error" "$S"/mirror*/Logs/PlayMode.log | sort -u | head
python - "$S/mirror/Logs/PlayMode.xml" "$S/mirror2/Logs/PlayMode.xml" <<'P'
import sys,xml.etree.ElementTree as T
for f in sys.argv[1:]:
  for c in T.parse(f).getroot().iter('test-case'):
    print(' ',c.get('result'),c.get('name'),round(float(c.get('duration')),1),(c.findtext('output') or '').strip()[:500],(c.findtext('failure/message') or '')[:500])
P
