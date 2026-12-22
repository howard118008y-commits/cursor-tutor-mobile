# 游標助教

看著你的畫面，用說的或打字問，它直接圈給你看、唸給你聽。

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

## 安裝

**Windows**：到 [Releases](../../releases) 下載 `.exe`，點兩下安裝，不用系統管理員密碼。Windows 可能會跳出「Windows 已保護您的電腦」，因為還沒有買程式簽章：按「其他資訊」→「仍要執行」。用說的問要先到「設定 → 隱私權與安全性 → 語音」打開「線上語音辨識」。

**Android**：還在試用，還沒開放下載。可以用 Android Studio 打開 `android/` 自己裝。

**iPhone**：還沒上架。有 Mac 的話，用 Xcode 打開 `ios/CursorTutor.xcodeproj`，選自己的帳號就能裝到自己的手機。「背面敲兩下」還沒在真的 iPhone 上試過。

## 開發

```
windows/   C#，用 Visual Studio 打開 windows/CursorTutor/CursorTutor.csproj
android/   Kotlin，用 Android Studio 打開這個資料夾
ios/       Swift，用 Xcode 打開 CursorTutor.xcodeproj
```

每次上傳都會自動編譯、跑規則檢查，再到真的 Windows 桌面和模擬手機上把主要功能用一遍（`windows/e2e`、`android/e2e`、`ios/e2e`），用的是假的模型伺服器，不會花到錢。
