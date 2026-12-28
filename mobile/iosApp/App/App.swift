import Shared
import SwiftUI

@main
struct MainApp: App {
    var body: some Scene {
        WindowGroup {
            SharedScreen().ignoresSafeArea()
        }
    }
}

struct SharedScreen: UIViewControllerRepresentable {
    func makeUIViewController(context: Context) -> UIViewController {
        MainViewControllerKt.MainViewController(maps: GoogleMapMaker())
    }

    func updateUIViewController(_ controller: UIViewController, context: Context) {}
}
