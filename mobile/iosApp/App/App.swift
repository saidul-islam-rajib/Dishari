import Shared
import SwiftUI

@main
struct MainApp: App {
    private let phone = PhoneApp(maps: GoogleMapMaker())

    var body: some Scene {
        WindowGroup {
            SharedScreen(phone: phone).ignoresSafeArea()
        }
    }
}

struct SharedScreen: UIViewControllerRepresentable {
    let phone: PhoneApp

    func makeUIViewController(context: Context) -> UIViewController {
        phone.createScreen()
    }

    func updateUIViewController(_ controller: UIViewController, context: Context) {}
}
