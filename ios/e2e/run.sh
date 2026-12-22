#!/bin/bash
# 在模擬 iPhone 上實際用一遍，每一步都拍照。
set -u
APP=$1; OUT=$2; HERE=$(dirname "$0"); ID=tw.heycheng.cursortutor.mobile
mkdir -p "$OUT"; exec > >(tee "$OUT/log.txt") 2>&1
failures=0
check() { if [ "$2" = "$3" ]; then echo "PASS $1"; else echo "FAIL $1：應該是「$3」，實際是「$2」"; failures=$((failures + 1)); fi; }
PHONE=$(xcrun simctl list devices available -j | python3 -c "
import json,sys
phones=[d for r,v in sorted(json.load(sys.stdin)['devices'].items()) if 'iOS' in r for d in v if d['name'].startswith('iPhone')]
print(next((d['udid'] for d in reversed(phones) if 'Pro' in d['name'] and 'Max' not in d['name']), phones[-1]['udid']))")
xcrun simctl boot "$PHONE"; xcrun simctl bootstatus "$PHONE" -b > /dev/null
xcrun simctl spawn "$PHONE" defaults write .GlobalPreferences AppleLanguages -array zh-Hant-TW
xcrun simctl spawn "$PHONE" defaults write .GlobalPreferences AppleLocale -string zh_TW
xcrun simctl shutdown "$PHONE"; xcrun simctl boot "$PHONE"; xcrun simctl bootstatus "$PHONE" -b > /dev/null
xcrun simctl status_bar "$PHONE" override --time 9:41 --batteryLevel 80
shot() { xcrun simctl io "$PHONE" screenshot "$OUT/$1.png" > /dev/null 2>&1; }
go() { xcrun simctl terminate "$PHONE" $ID > /dev/null 2>&1; env "$@" xcrun simctl launch "$PHONE" $ID > /dev/null; }

echo '[0.06, 0.445, 0.88, 0.045]' > "$OUT/target.json"
python3 "$HERE/../../android/e2e/server.py" "$OUT" & SERVER=$!; trap 'kill $SERVER' EXIT
xcrun simctl install "$PHONE" "$APP"
xcrun simctl privacy "$PHONE" grant microphone $ID
go X=1; sleep 6; shot 01_first
go SIMCTL_CHILD_TUTOR_BASE=http://127.0.0.1:8000/v1; sleep 4; shot 02_home
# 拿「設定」的畫面當作他要問的截圖。
xcrun simctl launch "$PHONE" com.apple.Preferences > /dev/null; sleep 5; shot question
xcrun simctl terminate "$PHONE" com.apple.Preferences
IMAGE="$PWD/$OUT/question.png"
go SIMCTL_CHILD_TUTOR_BASE=http://127.0.0.1:8000/v1 SIMCTL_CHILD_TUTOR_IMAGE="$IMAGE"; sleep 3; shot 03_picture
go SIMCTL_CHILD_TUTOR_BASE=http://127.0.0.1:8000/v1 SIMCTL_CHILD_TUTOR_IMAGE="$IMAGE" SIMCTL_CHILD_TUTOR_ASK=一般在哪裡; sleep 3; shot 04_answer; sleep 8; shot 05_done
check "有收到截圖" "$(grep -c '圖 1 張' "$OUT/server.txt")" 1
go SIMCTL_CHILD_TUTOR_BASE=http://127.0.0.1:9/v1 SIMCTL_CHILD_TUTOR_IMAGE="$IMAGE" SIMCTL_CHILD_TUTOR_ASK=連不上; sleep 5; shot 06_error
check "還活著" "$(xcrun simctl spawn "$PHONE" launchctl list | grep -c $ID)" 1
check "沒有當掉" "$(ls ~/Library/Logs/DiagnosticReports 2> /dev/null | grep -c CursorTutor)" 0
cp ~/Library/Logs/DiagnosticReports/CursorTutor* "$OUT/" 2> /dev/null
cat "$OUT/server.txt"; echo "失敗 $failures 項"; exit $failures
