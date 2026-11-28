import MapKit
import SwiftUI

/// The website's About page. Its text and photos ship with the app, so it works offline; they
/// are generated from the website by `ios/Tools/generate-about.py`.
struct AboutView: View {
    private let blocks = AboutContent.blocks()

    var body: some View {
        NavigationStack {
            ScrollView {
                LazyVStack(alignment: .leading, spacing: 14) {
                    PageIntro(eyebrow: "The project", title: "About")
                    ForEach(Array(blocks.enumerated()), id: \.offset) { _, block in
                        view(for: block)
                    }
                }
                .padding(16)
            }
            .fhScreen("About")
        }
    }

    @ViewBuilder
    private func view(for block: AboutBlock) -> some View {
        switch block.kind {
        case .season:
            VStack(alignment: .leading, spacing: 4) {
                Divider()
                Text(block.year ?? "")
                    .font(Theme.Typography.serif(28, relativeTo: .title))
                    .foregroundStyle(Theme.Colour.eyebrow)
                heading(block.text, size: 26)
            }
            .padding(.top, 12)
        case .h3:
            heading(block.text, size: 21).padding(.top, 10)
        case .h4:
            heading(block.text, size: 18).padding(.top, 6)
        case .h5:
            heading(block.text, size: 16)
        case .p:
            Text(markdown: block.text)
                .font(Theme.Typography.sans(15))
                .foregroundStyle(Theme.Colour.slate)
                .lineSpacing(4)
        case .signature:
            Text(markdown: block.text)
                .font(Theme.Typography.sans(13, relativeTo: .footnote))
                .foregroundStyle(Theme.Colour.sand)
                .frame(maxWidth: .infinity, alignment: .trailing)
                .multilineTextAlignment(.trailing)
        case .list:
            VStack(alignment: .leading, spacing: 4) {
                ForEach(block.items ?? [], id: \.self) { name in
                    Label(name, systemImage: "circle.fill")
                        .labelStyle(BulletLabelStyle())
                }
            }
        case .figure:
            VStack(spacing: 8) {
                ForEach(block.images ?? [], id: \.file) { picture in
                    if let image = AboutContent.image(named: picture.file) {
                        Image(uiImage: image)
                            .resizable()
                            .scaledToFit()
                            .frame(maxHeight: 540)
                            .clipShape(RoundedRectangle(cornerRadius: 12))
                            .accessibilityLabel(picture.alt)
                    }
                }
                caption(block.text)
            }
            .frame(maxWidth: .infinity)
        case .map:
            VStack(spacing: 8) {
                SightingsClusterMap(points: AboutContent.mapPoints())
                    .frame(height: 380)
                    .clipShape(RoundedRectangle(cornerRadius: 12))
                caption(block.text)
            }
        }
    }

    private func heading(_ text: String?, size: CGFloat) -> some View {
        Text(text ?? "")
            .font(Theme.Typography.serif(size, relativeTo: .title2))
            .foregroundStyle(Theme.Colour.ink)
            .accessibilityAddTraits(.isHeader)
    }

    private func caption(_ text: String?) -> some View {
        Text(text ?? "")
            .font(Theme.Typography.sans(13, relativeTo: .footnote))
            .italic()
            .foregroundStyle(Theme.Colour.sand)
            .multilineTextAlignment(.center)
            .frame(maxWidth: .infinity)
    }
}

private struct BulletLabelStyle: LabelStyle {
    func makeBody(configuration: Configuration) -> some View {
        HStack(spacing: 8) {
            configuration.icon.font(.system(size: 5)).foregroundStyle(Theme.Colour.teal)
            configuration.title.font(Theme.Typography.sans(15)).foregroundStyle(Theme.Colour.slate)
        }
    }
}

private extension Text {
    /// Renders the Markdown links in the generated content.
    init(markdown: String?) {
        let source = markdown ?? ""
        let options = AttributedString.MarkdownParsingOptions(interpretedSyntax: .inlineOnlyPreservingWhitespace)
        self.init((try? AttributedString(markdown: source, options: options)) ?? AttributedString(source))
    }
}

struct AboutBlock: Decodable {
    enum Kind: String, Decodable { case season, h3, h4, h5, p, signature, list, figure, map }

    struct Picture: Decodable {
        let file: String
        let alt: String
        let aspect: Double
    }

    let kind: Kind
    let text: String?
    let year: String?
    let items: [String]?
    let images: [Picture]?
}

struct MapPoint: Decodable {
    let latitude: Double
    let longitude: Double
    let ring: String
}

enum AboutContent {
    static func blocks() -> [AboutBlock] { decode("about-content") }
    static func mapPoints() -> [MapPoint] { decode("sightings-2025") }

    static func image(named file: String) -> UIImage? {
        Bundle.main.url(forResource: file, withExtension: nil).flatMap { UIImage(contentsOfFile: $0.path) }
    }

    private static func decode<T: Decodable>(_ resource: String) -> [T] {
        guard let url = Bundle.main.url(forResource: resource, withExtension: "json"),
              let data = try? Data(contentsOf: url) else { return [] }
        return (try? JSONDecoder().decode([T].self, from: data)) ?? []
    }
}

/// A clustered map; SwiftUI's `Map` cannot group nearby markers.
private struct SightingsClusterMap: UIViewRepresentable {
    let points: [MapPoint]

    func makeCoordinator() -> Coordinator { Coordinator() }

    func makeUIView(context: Context) -> MKMapView {
        let map = MKMapView()
        map.delegate = context.coordinator
        let annotations = points.map { point in
            let annotation = MKPointAnnotation()
            annotation.coordinate = CLLocationCoordinate2D(latitude: point.latitude, longitude: point.longitude)
            annotation.title = "Colour ring: \(point.ring)"
            return annotation
        }
        map.showAnnotations(annotations, animated: false)
        return map
    }

    func updateUIView(_ map: MKMapView, context: Context) {}

    final class Coordinator: NSObject, MKMapViewDelegate {
        func mapView(_ mapView: MKMapView, viewFor annotation: any MKAnnotation) -> MKAnnotationView? {
            guard annotation is MKPointAnnotation else { return nil } // clusters use the default view
            let view = MKMarkerAnnotationView(annotation: annotation, reuseIdentifier: "sighting")
            view.markerTintColor = UIColor(Theme.Colour.rust)
            view.clusteringIdentifier = "sightings"
            return view
        }
    }
}
