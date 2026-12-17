import SwiftUI
import WebKit

@main
struct CricketMockupApp: App {
    var body: some Scene {
        WindowGroup {
            GameView()
                .ignoresSafeArea()
                .statusBarHidden(true)
                .persistentSystemOverlays(.hidden)
        }
    }
}

struct GameView: UIViewRepresentable {
    func makeUIView(context: Context) -> WKWebView {
        let config = WKWebViewConfiguration()
        config.allowsInlineMediaPlayback = true
        config.mediaTypesRequiringUserActionForPlayback = []
        // App mode: game fills the screen, page chrome hidden, mode buttons below
        let css = """
        header,.notes{display:none!important}
        body{background:#060912;padding:0 env(safe-area-inset-right) 0 env(safe-area-inset-left)}
        .stage{width:min(100%,calc(100svh*16/9))!important;outline:0!important}
        .bar{margin-top:10px;padding-bottom:20px}
        *{-webkit-user-select:none;-webkit-touch-callout:none}
        """
        let js = "const s=document.createElement('style');s.textContent=`\(css)`;document.head.appendChild(s);"
        config.userContentController.addUserScript(WKUserScript(source: js, injectionTime: .atDocumentEnd, forMainFrameOnly: true))
        let web = WKWebView(frame: .zero, configuration: config)
        web.isOpaque = false
        web.backgroundColor = UIColor(red: 0.02, green: 0.04, blue: 0.07, alpha: 1)
        web.scrollView.bounces = false
        web.scrollView.contentInsetAdjustmentBehavior = .never
        if let url = Bundle.main.url(forResource: "batting-2d", withExtension: "html") {
            web.loadFileURL(url, allowingReadAccessTo: url.deletingLastPathComponent())
        }
        return web
    }
    func updateUIView(_ uiView: WKWebView, context: Context) {}
}
