import SwiftUI

/// The website's public menu as tabs: Record a sighting, Tracking, About, News and Statistics.
struct RootView: View {
    var body: some View {
        TabView {
            Tab("Record", systemImage: "square.and.pencil") {
                HomeView()
            }
            Tab("Tracking", systemImage: "location.magnifyingglass") {
                TrackingView()
            }
            Tab("About", systemImage: "info.circle") {
                AboutView()
            }
            Tab("News", systemImage: "newspaper") {
                NewsView()
            }
            Tab("Statistics", systemImage: "chart.bar") {
                StatisticsView()
            }
        }
    }
}
