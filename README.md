# 游標助教手機版

看著你的手機畫面，用說的問，它直接圈給你看、唸給你聽。

| | Android | iPhone |
|---|---|---|
| 怎麼叫它 | 點浮在畫面上的藍色三角形 | 手機背面敲兩下 |
| 圈在哪裡 | 直接畫在你正在用的 App 上 | 畫在剛拍的截圖上 |
| 需要的版本 | Android 10 以上 | iOS 18 以上 |

iPhone 不准任何 App 浮在別的 App 上面，所以改成截圖。Android 的系統「設定」和銀行 App 會把浮動視窗藏起來，在那裡面看不到三角形。

## 接哪個模型

用你自己的鑰匙，費用由你自己的帳號付：

- **Claude**、**GPT**、**Gemini**、**OpenRouter**
- **其他**：任何相容 OpenAI 格式的服務，包括自己電腦上的 Ollama、LM Studio

## 隱私

- 只有你發問時，才會拍一張當下的畫面，直接傳給你選的模型廠商。中間沒有我們的伺服器。
- 鑰匙加密存在手機裡（Android 用 Keystore，iPhone 用鑰匙圈），不會備份出去。
- 沒加密的 `http` 網址只能連自己家裡的網路。
- 畫面上有密碼、證件或別人的個資時，請先不要問。

## 安裝

**Android**：到 [Releases](../../releases) 下載 `.apk`，在手機上點開安裝。

**iPhone**：還沒上架。有 Mac 的話，用 Xcode 打開 `ios/CursorTutor.xcodeproj`，選自己的帳號就能裝到自己的手機。「背面敲兩下」還沒在真的 iPhone 上試過。

## 開發

```
android/   Kotlin，用 Android Studio 打開這個資料夾
ios/       Swift，用 Xcode 打開 CursorTutor.xcodeproj
```

每次上傳都會自動編譯、跑規則檢查，再到模擬手機上把主要功能用一遍（`android/e2e`、`ios/e2e`），用的是假的模型伺服器，不會花到錢。
