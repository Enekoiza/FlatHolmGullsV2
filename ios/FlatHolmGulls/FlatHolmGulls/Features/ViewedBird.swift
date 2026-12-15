/// A bird whose record is shown in a sheet, identified by the id the API gave its sighting.
struct ViewedBird: Identifiable {
    let publicId: String
    var id: String { publicId }
}
