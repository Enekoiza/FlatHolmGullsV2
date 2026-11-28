import MapKit
import SwiftUI

/// A map the observer taps to drop the pin where they saw the gull.
struct LocationPickerView: View {
    let coordinate: GeoPoint?
    let onPick: (GeoPoint) -> Void

    @State private var position: MapCameraPosition

    init(coordinate: GeoPoint?, onPick: @escaping (GeoPoint) -> Void) {
        self.coordinate = coordinate
        self.onPick = onPick

        let centre = coordinate ?? AppConfig.defaultMapCenter
        let span = coordinate == nil ? 0.08 : 0.01
        _position = State(initialValue: .region(MKCoordinateRegion(
            center: CLLocationCoordinate2D(latitude: centre.latitude, longitude: centre.longitude),
            span: MKCoordinateSpan(latitudeDelta: span, longitudeDelta: span))))
    }

    var body: some View {
        MapReader { proxy in
            Map(position: $position) {
                if let coordinate {
                    Marker("Sighting", coordinate: CLLocationCoordinate2D(
                        latitude: coordinate.latitude, longitude: coordinate.longitude))
                        .tint(Theme.Colour.rust)
                }
            }
            .mapStyle(.standard)
            .onTapGesture { point in
                if let tapped = proxy.convert(point, from: .local) {
                    onPick(GeoPoint(latitude: tapped.latitude, longitude: tapped.longitude))
                }
            }
        }
        .frame(height: 240)
        .clipShape(RoundedRectangle(cornerRadius: 12))
        .overlay(RoundedRectangle(cornerRadius: 12).stroke(Theme.Colour.line2, lineWidth: 1))
        .onChange(of: coordinate) { _, newValue in
            guard let newValue else { return }
            withAnimation {
                position = .region(MKCoordinateRegion(
                    center: CLLocationCoordinate2D(latitude: newValue.latitude, longitude: newValue.longitude),
                    span: MKCoordinateSpan(latitudeDelta: 0.01, longitudeDelta: 0.01)))
            }
        }
        .accessibilityLabel("Map. Tap to drop a pin where you saw the gull.")
    }
}
