# 游標助教

看著你的畫面，用說的或打字問，它直接圈給你看、唸給你聽。

## 下載

| 你的裝置 | 下載 |
|---|---|
| Windows 電腦 | **[下載 Windows 版](https://github.com/howard118008y-commits/cursor-tutor-mobile/releases/download/v0.1.0/cursor-tutor-0.1.0-windows.exe)**（78 MB） |
| Android 手機 | **[下載 Android 版](https://github.com/howard118008y-commits/cursor-tutor-mobile/releases/download/v0.1.0/cursor-tutor-0.1.0-android.apk)**（2 MB） |
| iPhone | 還不能直接下載：Apple 只准上架或付費開發者發的 App 用連結安裝。有 Mac 的話可以[自己裝到自己的手機](#iphone-怎麼裝) |

**Windows**：點兩下安裝，不用系統管理員密碼。跳出「Windows 已保護您的電腦」時，按「其他資訊」→「仍要執行」，因為還沒有買程式簽章。用說的問要先到「設定 → 隱私權與安全性 → 語音」打開「線上語音辨識」。

**Android**：用手機打開上面的連結，下載後點開。第一次會問要不要「允許安裝不明的應用程式」，允許後再點一次。這是試用簽章，以後換正式版時要先移除再裝。

### iPhone 怎麼裝

用 Mac 上的 Xcode 打開 `ios/CursorTutor.xcodeproj`，選自己的 Apple 帳號，接上手機按執行。免費帳號裝的 7 天後要再裝一次。「背面敲兩下」還沒在真的 iPhone 上試過。

## 各版本差在哪

| | Windows | Android | iPhone |
|---|---|---|---|
| 怎麼叫它 | 按 Ctrl + Alt + 空白鍵 | 點浮在畫面上的藍色三角形 | 手機背面敲兩下 |
| 圈在哪裡 | 直接畫在你正在用的程式上 | 直接畫在你正在用的 App 上 | 畫在剛拍的截圖上 |
| 需要的版本 | Windows 10（2004）以上 | Android 10 以上 | iOS 18 以上 |

iPhone 不准任何 App 浮在別的 App 上面，所以改成截圖。Android 的系統「設定」和銀行 App 會把浮動視窗藏起來，在那裡面看不到三角形。

## 接哪個模型

用你自己的鑰匙，費用由你自己的帳號付：

- **Claude**、**GPT**、**Gemini**、**OpenRouter**
- **其他**：任何相容 OpenAI 格式的服務，包括自己電腦上的 Ollama、LM Studio

## 隱私

- 只有你發問時，才會拍一張當下的畫面，直接傳給你選的模型廠商。中間沒有我們的伺服器。
- 鑰匙加密存在你的電腦或手機裡（Windows 用 DPAPI，Android 用 Keystore，iPhone 用鑰匙圈）。
- 沒加密的 `http` 網址只能連自己家裡的網路。
- 畫面上有密碼、證件或別人的個資時，請先不要問。

## 開發

```
windows/   C#，用 Visual Studio 打開 windows/CursorTutor/CursorTutor.csproj
android/   Kotlin，用 Android Studio 打開這個資料夾
ios/       Swift，用 Xcode 打開 CursorTutor.xcodeproj
```

每次上傳都會自動編譯、跑規則檢查，再到真的 Windows 桌面和模擬手機上把主要功能用一遍（`windows/e2e`、`android/e2e`、`ios/e2e`），用的是假的模型伺服器，不會花到錢。
