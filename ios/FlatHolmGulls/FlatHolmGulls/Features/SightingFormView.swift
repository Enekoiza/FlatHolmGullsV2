import PhotosUI
import SwiftData
import SwiftUI

/// The "Record a sighting" form. Same fields, order and wording as the website's `RecordPage`.
/// Saving writes to the on-device outbox and returns at once; uploading happens in the background.
struct SightingFormView: View {
    /// A rejected sighting being corrected, or `nil` for a new one.
    let editing: PendingSighting?

    @Environment(\.modelContext) private var context
    @Environment(\.dismiss) private var dismiss
    @Environment(ReferenceStore.self) private var reference
    @Environment(UploadService.self) private var uploads

    @State private var model: SightingFormModel
    @State private var pickerItems: [PhotosPickerItem] = []
    @State private var showCamera = false
    @State private var saveError: String?
    @State private var typedCoordinates = ""

    init(editing: PendingSighting? = nil, defaultSpecies: String) {
        self.editing = editing
        _model = State(initialValue: SightingFormModel(editing: editing, defaultSpecies: defaultSpecies))
    }

    private var coloursAreFixed: Bool { !reference.colours.isEmpty }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                if let message = editing?.lastError {
                    MessageBanner(tone: .error, message: message)
                }

                VStack(alignment: .leading, spacing: 16) {
                    ringAndSpecies
                    dateAndColour
                    observer
                    conditionField
                    notesField
                    photosField
                    locationField
                }
                .fhCard()

                Button(action: submit) {
                    Text(editing == nil ? "Save sighting" : "Save changes")
                }
                .buttonStyle(PrimaryButtonStyle())
                .disabled(model.isProcessingPhotos)

                Text("Your sighting is saved on this device and uploaded automatically as soon as you have a connection.")
                    .font(Theme.Typography.sans(12.5, relativeTo: .footnote))
                    .foregroundStyle(Theme.Colour.slate)
            }
            .padding(16)
        }
        .scrollDismissesKeyboard(.interactively)
        .background(Theme.Colour.parchment.ignoresSafeArea())
        .navigationTitle(editing == nil ? "Record a sighting" : "Edit sighting")
        .navigationBarTitleDisplayMode(.inline)
        .toolbarBackground(Theme.Colour.navy, for: .navigationBar)
        .toolbarBackground(.visible, for: .navigationBar)
        .toolbarColorScheme(.dark, for: .navigationBar)
        .environment(\.locale, Locale(identifier: "en_GB"))
        .fullScreenCover(isPresented: $showCamera) {
            CameraPicker { data in
                Task { await model.addCameraPhoto(data) }
                if model.coordinate == nil {
                    Task { await model.useCurrentLocation() }
                }
            }
            .ignoresSafeArea()
        }
        .onChange(of: pickerItems) { _, items in
            guard !items.isEmpty else { return }
            Task {
                await model.addPhotos(from: items)
                pickerItems = []
            }
        }
        .onAppear {
            if model.colour.isEmpty, let first = reference.colours.first {
                model.colour = first
            }
        }
        .alert("Could not save", isPresented: Binding(get: { saveError != nil }, set: { if !$0 { saveError = nil } })) {
            Button("OK", role: .cancel) {}
        } message: {
            Text(saveError ?? "")
        }
    }

    // MARK: Sections

    private var ringAndSpecies: some View {
        VStack(alignment: .leading, spacing: 16) {
            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: "Colour ring code", required: true)
                TextField("e.g. F:J64, F:654 or 6JK", text: $model.ringCode)
                    .textInputAutocapitalization(.characters)
                    .autocorrectionDisabled()
                    .font(Theme.Typography.mono(14.5))
                    .fhInput(isInvalid: model.errors[.ring] != nil)
                    .onChange(of: model.ringCode) { _, value in
                        let upper = value.uppercased()
                        if upper != value { model.ringCode = upper }
                        model.errors[.ring] = nil
                    }
                FieldError(message: model.errors[.ring])
            }

            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: "Species")
                Picker("Species", selection: $model.species) {
                    ForEach(reference.species, id: \.value) { option in
                        Text(option.label).tag(option.value)
                    }
                }
                .pickerStyle(.menu)
                .tint(Theme.Colour.ink)
                .frame(maxWidth: .infinity, alignment: .leading)
                .fhInput()
            }
        }
    }

    private var dateAndColour: some View {
        VStack(alignment: .leading, spacing: 16) {
            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: "Date seen", required: true)
                DatePicker("Date seen", selection: $model.date, in: ...model.latestSelectableDate, displayedComponents: .date)
                    .labelsHidden()
                    .tint(Theme.Colour.rust)
                    .frame(maxWidth: .infinity, alignment: .leading)
                FieldError(message: model.errors[.date])
            }

            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: "Ring colour", required: true)
                if coloursAreFixed {
                    Picker("Ring colour", selection: $model.colour) {
                        ForEach(reference.colours, id: \.self) { name in
                            Text(name).tag(name)
                        }
                    }
                    .pickerStyle(.menu)
                    .tint(Theme.Colour.ink)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .fhInput(isInvalid: model.errors[.colour] != nil)
                } else {
                    TextField("e.g. Orange", text: $model.colour)
                        .fhInput(isInvalid: model.errors[.colour] != nil)
                }
                FieldError(message: model.errors[.colour])
            }
        }
    }

    private var observer: some View {
        VStack(alignment: .leading, spacing: 16) {
            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: "Observer name")
                TextField("Your name", text: $model.observerName)
                    .textContentType(.name)
                    .fhInput()
            }

            VStack(alignment: .leading, spacing: 6) {
                FieldLabel(text: "Email")
                TextField("you@example.com", text: $model.email)
                    .textContentType(.emailAddress)
                    .keyboardType(.emailAddress)
                    .textInputAutocapitalization(.never)
                    .autocorrectionDisabled()
                    .fhInput()
                    .onChange(of: model.email) { _, value in
                        if value.trimmingCharacters(in: .whitespaces).isEmpty {
                            model.notifyOnFutureSightings = false
                        }
                    }
            }

            Toggle(isOn: $model.rememberDetails) {
                Text("Remember my name and email on this device. Remembering them doesn't send them anywhere.")
                    .font(Theme.Typography.sans(13, relativeTo: .footnote))
                    .foregroundStyle(Theme.Colour.slate)
            }
            .tint(Theme.Colour.rust)
            .onChange(of: model.rememberDetails) { _, isOn in
                model.rememberDetailsChanged(to: isOn)
            }

            PrivacyLink()

            if model.hasEmail {
                Toggle(isOn: $model.notifyOnFutureSightings) {
                    Text("Email me at \(model.email.trimmingCharacters(in: .whitespaces)) whenever someone else reports a new sighting of this gull.")
                        .font(Theme.Typography.sans(13, relativeTo: .footnote))
                        .foregroundStyle(Theme.Colour.slate)
                }
                .tint(Theme.Colour.rust)
                .padding(12)
                .background(Theme.Colour.cream3, in: RoundedRectangle(cornerRadius: 10))
                .overlay(RoundedRectangle(cornerRadius: 10).stroke(Theme.Colour.line2, lineWidth: 1))
            }
        }
    }

    private var conditionField: some View {
        VStack(alignment: .leading, spacing: 6) {
            FieldLabel(text: "Bird condition")
            ConditionPicker(selection: $model.status)
        }
    }

    private var notesField: some View {
        VStack(alignment: .leading, spacing: 6) {
            FieldLabel(text: "Condition / behaviour notes")
            TextField("Plumage, behaviour, company, any injuries…", text: $model.notes, axis: .vertical)
                .lineLimit(3...8)
                .fhInput()
                .onChange(of: model.notes) { _, value in
                    if value.count > 2000 { model.notes = String(value.prefix(2000)) }
                }
        }
    }

    private var photosField: some View {
        VStack(alignment: .leading, spacing: 10) {
            FieldLabel(text: "Photos")

            if !model.photos.isEmpty {
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 10) {
                        ForEach(model.photos) { photo in
                            Image(uiImage: photo.thumbnail)
                                .resizable()
                                .scaledToFill()
                                .frame(width: 84, height: 84)
                                .clipShape(RoundedRectangle(cornerRadius: 10))
                                .overlay(alignment: .topTrailing) {
                                    Button {
                                        model.removePhoto(photo)
                                    } label: {
                                        Image(systemName: "xmark.circle.fill")
                                            .font(.system(size: 22))
                                            .foregroundStyle(.white, Theme.Colour.navy)
                                    }
                                    .padding(4)
                                    .accessibilityLabel("Remove photo")
                                }
                        }
                    }
                }
            }

            HStack(spacing: 10) {
                PhotosPicker(
                    selection: $pickerItems,
                    maxSelectionCount: max(model.remainingPhotoSlots, 1),
                    matching: .images
                ) {
                    Label("Choose photos", systemImage: "photo.on.rectangle")
                }
                .buttonStyle(SecondaryButtonStyle())
                .disabled(model.remainingPhotoSlots == 0)

                if CameraPicker.isAvailable {
                    Button {
                        showCamera = true
                    } label: {
                        Label("Take photo", systemImage: "camera")
                    }
                    .buttonStyle(SecondaryButtonStyle())
                    .disabled(model.remainingPhotoSlots == 0)
                }

                if model.isProcessingPhotos {
                    ProgressView()
                }
            }

            Text("Up to \(AppConfig.maxPhotos) photos. The photo's date is used if it has one.")
                .font(Theme.Typography.sans(12, relativeTo: .caption))
                .foregroundStyle(Theme.Colour.slate)
        }
    }

    private var locationField: some View {
        VStack(alignment: .leading, spacing: 10) {
            FieldLabel(text: "Where was it seen?", required: true)

            LocationPickerView(coordinate: model.coordinate) { point in
                model.setPin(point)
            }

            HStack(spacing: 10) {
                Button {
                    Task { await model.useCurrentLocation() }
                } label: {
                    Label("Use my location", systemImage: "location")
                }
                .buttonStyle(SecondaryButtonStyle())
                .disabled(model.isLocating)

                if model.isLocating {
                    ProgressView()
                }
            }

            VStack(alignment: .leading, spacing: 6) {
                HStack(spacing: 10) {
                    TextField("Or type coordinates", text: $typedCoordinates)
                        .textInputAutocapitalization(.characters)
                        .autocorrectionDisabled()
                        .keyboardType(.numbersAndPunctuation)
                        .submitLabel(.done)
                        .onSubmit { model.applyTypedCoordinates(typedCoordinates) }
                        .font(Theme.Typography.mono(14, relativeTo: .body))
                        .textFieldStyle(.roundedBorder)
                        .accessibilityLabel("Coordinates")
                        .accessibilityHint("Decimal degrees such as 51.3783, -3.1206, or degrees, minutes and seconds such as 51°22'42\"N 3°07'14\"W")

                    Button("Set pin") { model.applyTypedCoordinates(typedCoordinates) }
                        .buttonStyle(SecondaryButtonStyle())
                        .disabled(typedCoordinates.trimmingCharacters(in: .whitespaces).isEmpty)
                }
                if let entryError = model.coordinateEntryError {
                    Text(entryError)
                        .font(Theme.Typography.sans(12.5, relativeTo: .footnote))
                        .foregroundStyle(Theme.Colour.rust)
                }
            }

            if let coordinate = model.coordinate {
                Text(String(format: "Pin at %.5f, %.5f", coordinate.latitude, coordinate.longitude))
                    .font(Theme.Typography.mono(12, relativeTo: .caption))
                    .foregroundStyle(Theme.Colour.slate)
            }
            if let message = model.locationMessage {
                Text(message)
                    .font(Theme.Typography.sans(12.5, relativeTo: .footnote))
                    .foregroundStyle(Theme.Colour.slate)
            }
            FieldError(message: model.errors[.location])
        }
        .onChange(of: model.coordinate) { typedCoordinates = "" }
        .onChange(of: typedCoordinates) { model.coordinateEntryError = nil }
    }

    // MARK: Saving

    private func submit() {
        guard model.validate(coloursAreFixed: coloursAreFixed) else { return }

        do {
            try model.save(in: context, replacing: editing)
            uploads.flush()
            dismiss()
        } catch {
            saveError = "This sighting could not be saved on your device. Check that it has free space and try again."
        }
    }
}
