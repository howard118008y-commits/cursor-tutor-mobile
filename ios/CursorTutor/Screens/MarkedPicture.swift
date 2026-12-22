import SwiftUI

/// 截圖，加上模型圈的地方。
struct MarkedPicture: View {
    let picture: UIImage
    let marks: [Mark]
    @State private var progress = 0.0

    var body: some View {
        Image(uiImage: picture)
            .resizable()
            .scaledToFit()
            .overlay {
                GeometryReader { geometry in
                    ForEach(Array(marks.enumerated()), id: \.offset) { item in MarkView(mark: item.element, size: geometry.size) }
                    if let tip = marks.first.map({ $0.tip(in: geometry.size) }) {
                        TutorTriangle()
                            .fill(Color.brandDeep)
                            .frame(width: 26, height: 26)
                            .shadow(color: .brandDeep, radius: 8)
                            .position(x: min(tip.x + 8, geometry.size.width - 12), y: tip.y + 8 + (1 - progress) * 160)
                    }
                }
                .opacity(progress)
            }
            .clipShape(.rect(cornerRadius: 14))
            .overlay { RoundedRectangle(cornerRadius: 14).stroke(.white.opacity(0.15)) }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .accessibilityElement(children: .ignore)
            .accessibilityLabel(description)
            .onChange(of: marks, initial: true) {
                progress = 0
                guard !marks.isEmpty else { return }
                withAnimation(.easeOut(duration: 0.5)) { progress = 1 }
            }
    }

    private var description: String {
        let labels = marks.map(\.label).filter { !$0.isEmpty }
        return labels.isEmpty ? "你的截圖" : "你的截圖，圈起來的是：\(labels.joined(separator: "、"))"
    }
}

private struct MarkView: View {
    let mark: Mark
    let size: CGSize
    private let style = StrokeStyle(lineWidth: 3.5, lineCap: .round, lineJoin: .round)

    var body: some View {
        ZStack {
            switch mark {
            case .region(let isCircle, _, _):
                let area = mark.area(in: size)
                RoundedRectangle(cornerRadius: isCircle ? min(area.width, area.height) / 2 : 10)
                    .path(in: area)
                    .stroke(Color.mark, style: style)
            case .arrow(let from, let to, _):
                arrow(from: from.scaled(to: size), to: to.scaled(to: size)).stroke(Color.mark, style: style)
            }
            if !mark.label.isEmpty { label }
        }
        .shadow(color: .black.opacity(0.5), radius: 3, y: 1)
    }

    private var label: some View {
        // 箭頭的字寫在起點，才不會跟它指的那個圈疊在一起。
        let area = if case .arrow(let from, _, _) = mark { CGRect(origin: from.scaled(to: size), size: .zero) } else { mark.area(in: size) }
        let isBelow = area.maxY + 34 < size.height
        // 估一下字的寬度，靠邊時往內移，才不會被切掉。
        let halfWidth = Double(mark.label.count) * 7 + 14
        return Text(mark.label)
            .font(.system(size: 13, weight: .bold))
            .foregroundStyle(.black)
            .fixedSize()
            .padding(.horizontal, 9)
            .padding(.vertical, 4)
            .background(Color.mark, in: .capsule)
            .position(
                x: min(max(area.midX, halfWidth), max(halfWidth, size.width - halfWidth)),
                y: isBelow ? area.maxY + 18 : max(area.minY - 18, 14)
            )
    }

    private func arrow(from: CGPoint, to: CGPoint) -> Path {
        Path { path in
            path.move(to: from)
            path.addLine(to: to)
            let angle = atan2(to.y - from.y, to.x - from.x)
            let length = min(16, hypot(to.x - from.x, to.y - from.y) / 2)
            for side in [-0.5, 0.5] {
                path.move(to: to)
                path.addLine(to: CGPoint(x: to.x - length * cos(angle + side), y: to.y - length * sin(angle + side)))
            }
        }
    }
}

extension Mark {
    var label: String {
        switch self {
        case .region(_, _, let label), .arrow(_, _, let label): label
        }
    }

    /// 在畫面上實際佔的範圍。圈稍微畫大一點，不要壓到按鈕上的字。
    func area(in size: CGSize) -> CGRect {
        switch self {
        case .region(_, let rect, _):
            CGRect(x: rect.minX * size.width, y: rect.minY * size.height, width: rect.width * size.width, height: rect.height * size.height)
                .insetBy(dx: -5, dy: -5)
                .intersection(CGRect(origin: .zero, size: size).insetBy(dx: 2, dy: 2))
        case .arrow(_, let to, _):
            CGRect(x: to.x * size.width - 10, y: to.y * size.height - 10, width: 20, height: 20)
        }
    }

    /// 三角形要指的地方。
    func tip(in size: CGSize) -> CGPoint {
        let area = area(in: size)
        return CGPoint(x: area.maxX, y: area.midY)
    }
}

private extension CGPoint {
    func scaled(to size: CGSize) -> CGPoint { CGPoint(x: x * size.width, y: y * size.height) }
}
