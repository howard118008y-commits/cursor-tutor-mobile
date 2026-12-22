import SwiftUI

struct GuideView: View {
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        NavigationStack {
            GuideSteps()
                .navigationTitle("敲兩下就問")
                .navigationBarTitleDisplayMode(.inline)
                .toolbar { ToolbarItem(placement: .confirmationAction) { Button("完成") { dismiss() } } }
        }
        .preferredColorScheme(.dark)
    }
}

/// iPhone 不准 App 浮在別的 App 上面，所以用「背面輕點」來叫它。只要設定一次。
struct GuideSteps: View {
    var body: some View {
        List {
            Section("先做一個捷徑") {
                step(1, "打開「捷徑」App，按右上角的 ＋")
                step(2, "搜尋「拍攝螢幕截圖」，點一下加進去")
                step(3, "再搜尋「拿截圖問助教」，點一下加進去")
                step(4, "按右上角的「完成」")
                Link("打開捷徑 App", destination: URL(string: "shortcuts://create-shortcut")!)
            }
            Section("再設定敲兩下") {
                step(5, "打開「設定」，點「輔助使用」，再點「觸控」")
                step(6, "拉到最下面，點「背面輕點」")
                step(7, "點「點兩下」，選剛剛做的捷徑")
            }
            Section {
                Text("好了。在任何 App 裡，手機背面敲兩下，就會截圖過來開始聽你問。第一次會問要不要允許，按「允許」。")
            }
        }
    }

    private func step(_ number: Int, _ text: String) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 12) {
            Text("\(number)").font(.headline.monospacedDigit()).foregroundStyle(Color.brand)
            Text(text)
        }
    }
}
