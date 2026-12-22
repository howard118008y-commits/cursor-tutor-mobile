import SwiftUI

@main
struct CursorTutorApp: App {
    @State private var tutor = Tutor.shared

    var body: some Scene {
        WindowGroup {
            HomeView(tutor: tutor)
                .preferredColorScheme(.dark)
                .tint(.brand)
                .task { tutor.runTestIfAsked() }
        }
    }
}

extension Color {
    static let brand = Color(red: 0.42, green: 0.65, blue: 1)
    static let brandDeep = Color(red: 0.23, green: 0.51, blue: 0.96)
    static let mark = Color(red: 0.96, green: 0.71, blue: 0.22)
    static let page = Color(red: 0.055, green: 0.067, blue: 0.086)
    static let card = Color(red: 0.10, green: 0.12, blue: 0.16)
}
