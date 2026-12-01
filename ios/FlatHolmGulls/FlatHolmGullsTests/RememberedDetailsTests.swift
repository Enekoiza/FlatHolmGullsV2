import Foundation
import SwiftData
import Testing
@testable import FlatHolmGulls

/// Serialised because every test reads and writes the same Keychain item.
@MainActor
@Suite(.serialized)
struct RememberedDetailsTests {
    private func makeContext() throws -> ModelContext {
        let configuration = ModelConfiguration(isStoredInMemoryOnly: true)
        return ModelContext(try ModelContainer(for: PendingSighting.self, configurations: configuration))
    }

    private func makeSighting() -> PendingSighting {
        PendingSighting(
            colourRingCode: "F:J64", ringColour: "Orange", status: "Alive", species: "HerringGull",
            sightingDate: .now, latitude: 51.38, longitude: -3.12,
            observerName: nil, email: nil, notes: nil, notifyOnFutureSightings: false, photoFileNames: [])
    }

    @Test func switchingTheSettingOffForgetsTheDetails() {
        RememberedDetails.clear()
        defer { RememberedDetails.clear() }
        RememberedDetails.save(.init(name: "Jane", email: "jane@example.com"))

        let model = SightingFormModel(defaultSpecies: "HerringGull")
        #expect(model.rememberDetails)

        model.rememberDetails = false
        model.rememberDetailsChanged(to: false)

        #expect(RememberedDetails.load() == nil)
    }

    @Test func editingARejectedSightingKeepsRememberedDetails() throws {
        RememberedDetails.clear()
        defer { RememberedDetails.clear() }
        RememberedDetails.save(.init(name: "Jane", email: "jane@example.com"))

        let context = try makeContext()
        let sighting = makeSighting()
        context.insert(sighting)
        defer { OutboxFiles.remove(for: sighting.id) }

        let model = SightingFormModel(editing: sighting, defaultSpecies: "HerringGull")
        #expect(model.rememberDetails)

        try model.save(in: context, replacing: sighting)

        #expect(RememberedDetails.load() == RememberedDetails.Details(name: "Jane", email: "jane@example.com"))
    }

    @Test func editingASightingWithOtherDetailsKeepsRememberedDetails() throws {
        RememberedDetails.clear()
        defer { RememberedDetails.clear() }
        RememberedDetails.save(.init(name: "Jane", email: "jane@example.com"))

        let context = try makeContext()
        let sighting = makeSighting()
        sighting.observerName = "Bob"
        sighting.email = "bob@example.com"
        context.insert(sighting)
        defer { OutboxFiles.remove(for: sighting.id) }

        let model = SightingFormModel(editing: sighting, defaultSpecies: "HerringGull")
        #expect(model.rememberDetails)

        try model.save(in: context, replacing: sighting)

        #expect(RememberedDetails.load() == RememberedDetails.Details(name: "Jane", email: "jane@example.com"))
        #expect(sighting.observerName == "Bob")
    }

    @Test func switchingTheSettingBackOnDuringAnEditRemembersTheFormDetails() throws {
        RememberedDetails.clear()
        defer { RememberedDetails.clear() }
        RememberedDetails.save(.init(name: "Jane", email: "jane@example.com"))

        let context = try makeContext()
        let sighting = makeSighting()
        sighting.observerName = "Bob"
        sighting.email = "bob@example.com"
        context.insert(sighting)
        defer { OutboxFiles.remove(for: sighting.id) }

        let model = SightingFormModel(editing: sighting, defaultSpecies: "HerringGull")

        model.rememberDetails = false
        model.rememberDetailsChanged(to: false)
        #expect(RememberedDetails.load() == nil)

        model.rememberDetails = true
        model.rememberDetailsChanged(to: true)
        try model.save(in: context, replacing: sighting)

        #expect(RememberedDetails.load() == RememberedDetails.Details(name: "Bob", email: "bob@example.com"))
    }
}
