import Charts
import SwiftUI

/// The website's `StatisticsPage`, drawn with Swift Charts.
struct StatisticsView: View {
    @State private var path: [StatisticsResult.OldestBird.ID] = []
    @State private var birds: [String: BirdQuery] = [:]

    var body: some View {
        NavigationStack(path: $path) {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    PageIntro(
                        eyebrow: "Statistics", title: "Project statistics",
                        description: "A look at the numbers behind the ringing project: how many sightings come in each year, where our reporters are visiting from, and the oldest gulls still being seen.")
                    RemoteContent(load: { try await APIClient().statistics() }) { statistics in
                        VStack(spacing: 16) {
                            byYear(statistics.sightingsByYear)
                            countries(statistics.visitorCountries)
                            oldest(statistics.oldestLivingBirds)
                        }
                    }
                }
                .padding(16)
            }
            .fhScreen("Statistics")
            .navigationDestination(for: String.self) { ring in
                if let query = birds[ring] {
                    BirdLookupView(query: query)
                }
            }
        }
    }

    private func byYear(_ years: [StatisticsResult.Year]) -> some View {
        card("Sightings by year", "Number of sighting reports submitted each year.",
             empty: years.isEmpty ? "No sightings recorded yet." : nil) {
            Chart(years) { year in
                BarMark(x: .value("Year", String(year.year)), y: .value("Sightings", year.sightings))
                    .foregroundStyle(Theme.Colour.teal)
            }
            .chartScrollableAxes(.horizontal)
            .chartXVisibleDomain(length: 10)
            .chartScrollPosition(initialX: String(years[max(years.count - 10, 0)].year))
            .frame(height: 260)
        }
    }

    private func countries(_ countries: [StatisticsResult.Country]) -> some View {
        card("Where our reporters come from", "Countries of visitors who have submitted a sighting, by IP-derived location.",
             empty: countries.isEmpty ? "No submissions recorded yet." : nil) {
            Chart(countries) { country in
                BarMark(x: .value("Reporters", country.visitors), y: .value("Country", country.name))
                    .foregroundStyle(Theme.Colour.tealDeep)
                    .annotation(position: .trailing) { Text("\(country.visitors)").font(.caption2) }
            }
            .chartYScale(domain: countries.map(\.name))
            .frame(height: max(CGFloat(countries.count) * 34, 200))
        }
    }

    private func oldest(_ oldest: [StatisticsResult.OldestBird]) -> some View {
        card("Oldest gulls still flying", "Years between ringing and the most recent sighting. Tap a bird to see its full record.",
             empty: oldest.isEmpty ? "No living, ringed birds on record yet." : nil) {
            VStack(spacing: 12) {
                Chart(oldest) { bird in
                    BarMark(x: .value("Years", bird.yearsSinceRinging), y: .value("Ring", bird.ring))
                        .foregroundStyle(Theme.Colour.rust)
                        .annotation(position: .trailing) { Text("\(bird.yearsSinceRinging)").font(.caption2) }
                }
                .chartYScale(domain: oldest.map(\.ring))
                .frame(height: max(CGFloat(oldest.count) * 34, 200))

                ForEach(oldest) { bird in
                    Button {
                        birds[bird.ring] = .colourRing(code: bird.colourRingCode, colour: bird.colourRingColour)
                        path.append(bird.ring)
                    } label: {
                        HStack {
                            RingSwatch(colour: bird.colourRingColour)
                            Text(bird.ring).font(Theme.Typography.mono(14))
                            Spacer()
                            Text("ringed \(String(bird.ringedYear))")
                                .font(Theme.Typography.sans(12.5, relativeTo: .footnote))
                            Image(systemName: "chevron.right")
                        }
                        .foregroundStyle(Theme.Colour.tealDeep)
                        .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                }
            }
        }
    }

    private func card(
        _ title: String, _ subtitle: String, empty: String?, @ViewBuilder content: () -> some View
    ) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(title)
                .font(Theme.Typography.serif(20, relativeTo: .title3))
                .foregroundStyle(Theme.Colour.ink)
            Text(subtitle)
                .font(Theme.Typography.sans(13.5, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.slate)
            if let empty {
                Text(empty).foregroundStyle(Theme.Colour.slate)
            } else {
                content()
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .fhCard()
    }
}

/// Fetches one bird and shows its record.
struct BirdLookupView: View {
    let query: BirdQuery

    var body: some View {
        RemoteContent(load: {
            guard let record = try await APIClient().lookupBird(query).first else {
                throw APIError(message: "No bird record found for this ring.")
            }
            return record
        }) { record in
            BirdRecordView(record: record)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .fhScreen("Individual record")
    }
}
