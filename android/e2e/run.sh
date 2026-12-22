#!/bin/bash
# 在模擬手機上把主要功能用一遍，每一步都拍照。
set -u
APK=$1; OUT=$2; PREVIEW=${3:-}; HERE=$(dirname "$0"); APP=tw.heycheng.cursortutor
mkdir -p "$OUT"; exec > >(tee "$OUT/log.txt") 2>&1
failures=0
check() { if [ "$2" = "$3" ]; then echo "PASS $1"; else echo "FAIL $1：應該是「$3」，實際是「$2」"; failures=$((failures + 1)); fi; }
shot() { adb exec-out screencap -p > "$OUT/$1.png"; }
ui() { python3 "$HERE/ui.py" "$@"; }
say() { adb shell am broadcast -n $APP/.DebugReceiver --es ask "$1" > /dev/null; }
focus() { adb shell dumpsys window | grep -m1 mCurrentFocus; }
alive() { adb shell pidof $APP > /dev/null && echo yes || echo no; }

python3 "$HERE/server.py" "$OUT" & SERVER=$!
trap 'kill $SERVER' EXIT
adb root > /dev/null; sleep 3; adb wait-for-device
adb shell "setprop persist.sys.locale zh-TW; stop; sleep 2; start"; sleep 5
adb wait-for-device; until [ "$(adb shell getprop sys.boot_completed | tr -d '\r')" = 1 ] && adb shell pm path android > /dev/null 2>&1; do sleep 3; done; sleep 20
adb shell settings put system screen_off_timeout 1800000; adb shell input keyevent 82
adb install -r "$APK"
adb shell pm grant $APP android.permission.RECORD_AUDIO
adb shell pm grant $APP android.permission.POST_NOTIFICATIONS 2> /dev/null
adb shell am start -W -n $APP/.ui.MainActivity > /dev/null; sleep 4; shot 01_first
adb shell appops set $APP SYSTEM_ALERT_WINDOW allow
adb shell appops set $APP PROJECT_MEDIA allow
adb shell am force-stop $APP
adb shell am broadcast -n $APP/.DebugReceiver --es base http://10.0.2.2:8000/v1 > /dev/null
adb shell am start -W -n $APP/.ui.MainActivity > /dev/null; sleep 4; shot 02_ready
ui tap 測試; sleep 3; shot 03_models; adb shell input keyevent 4; sleep 1
adb shell input swipe 500 1800 500 700 300; sleep 1
ui tap 開始; sleep 3
# 沒有自動同意時，按手機跳出來的同意視窗。
adb shell uiautomator dump /sdcard/ui.xml > /dev/null; ui tap "開始|立即開始|Start now|分享螢幕|Share screen" > /dev/null 2>&1; sleep 4
shot 04_started
check "服務有在跑" "$(adb shell dumpsys activity services $APP | grep -c 'isForeground=true')" 1

# 系統的「設定」會把所有浮動視窗藏起來，所以用時鐘 App 來測。
adb shell am start -W -a android.intent.action.SHOW_ALARMS > /dev/null; sleep 6; shot 05_clock
TARGET="計時器|Timer|定時器"
ui area "$TARGET" "$OUT/target.json"
say "計時器在哪裡"; sleep 3.5; shot 06_answer; sleep 7; shot 07_choices
check "有收到截圖" "$(grep -c '圖 1 張' "$OUT/server.txt")" 1
say "計時器在哪裡"; sleep 3.5
ui tap "$TARGET"; sleep 2; shot 08_through
check "圈底下的按鈕按得到" "$(ui selected "$TARGET" | tail -1)" yes
sleep 14
say "慢慢說"; sleep 3; shot 09_speaking
SIZE=$(adb shell wm size | grep -oE '[0-9]+x[0-9]+' | tail -1); W=${SIZE%x*}; H=${SIZE#*x}
DENSITY=$(adb shell wm density | grep -oE '[0-9]+' | tail -1)
BX=$((W - 42 * DENSITY / 160)); BY=$((H * 62 / 100 + 30 * DENSITY / 160))
adb shell input tap $BX $BY; sleep 1; shot 10_stopped
adb shell input tap $BX $BY; sleep 2; shot 11_listen; sleep 10; shot 12_after_listen
adb shell input tap $BX $BY; sleep 1
adb shell input swipe $BX $BY $BX $BY 900; sleep 1; shot 13_menu
adb shell input tap $((BX - 170 * DENSITY / 160)) $((BY - 48 * DENSITY / 160)); # 選單第一個：打字問
 sleep 2; shot 14_ask
adb shell input text hello; adb shell input keyevent 66; sleep 5; shot 15_typed; sleep 14
adb shell settings put system accelerometer_rotation 0; adb shell settings put system user_rotation 1; sleep 4
say "慢慢橫的"; sleep 4; shot 16_landscape; adb shell settings put system user_rotation 0; sleep 4; shot 17_back
check "打字也能問" "$(grep -c hello "$OUT/server.txt")" 1
check "還活著" "$(alive)" yes
adb shell am start -W -n $APP/.ui.MainActivity > /dev/null; sleep 2; adb shell input swipe 500 1800 500 700 300; adb shell input swipe 500 1800 500 700 300; sleep 1; ui tap 結束; sleep 3; shot 18_ended
check "結束後服務停了" "$(adb shell dumpsys activity services $APP | grep -c 'isForeground=true')" 0
if [ -n "$PREVIEW" ]; then
  # 給別人用的版本有把程式縮小，確認縮小後還是正常。
  adb uninstall $APP > /dev/null; adb install "$PREVIEW"
  adb shell appops set $APP SYSTEM_ALERT_WINDOW allow; adb shell appops set $APP PROJECT_MEDIA allow; adb shell pm grant $APP android.permission.RECORD_AUDIO
  adb shell am start -W -n $APP/.ui.MainActivity > /dev/null; sleep 4; ui tap 其他; sleep 1
  ui tap 網址; adb shell input text http://10.0.2.2:8000/v1; adb shell input keyevent 61; sleep 1; ui tap 測試; sleep 3; shot 19_preview
  adb shell input keyevent 4; sleep 1; ui tap 模型; adb shell input text test-model; adb shell input keyevent 4; sleep 1
  adb shell input swipe 500 1800 500 700 300; sleep 1; ui tap 開始; sleep 4
  check "試用版能開始" "$(adb shell dumpsys activity services $APP | grep -c 'isForeground=true')" 1
  adb shell am start -W -a android.intent.action.SHOW_ALARMS > /dev/null; sleep 3
  adb shell input swipe $BX $BY $BX $BY 900; sleep 1; adb shell input tap $((BX - 170 * DENSITY / 160)) $((BY - 48 * DENSITY / 160)); sleep 2
  adb shell input text preview; adb shell input keyevent 66; sleep 5; shot 20_preview_answer
  check "試用版能問" "$(grep -c preview "$OUT/server.txt")" 1
fi
cat "$OUT/server.txt"
adb logcat -d -b crash | tail -60 > "$OUT/crash.txt"; check "沒有當掉" "$(grep -c $APP "$OUT/crash.txt")" 0
adb logcat -d | grep -E "cursortutor|AndroidRuntime" | tail -200 > "$OUT/logcat.txt"
echo "失敗 $failures 項"; exit $failures
