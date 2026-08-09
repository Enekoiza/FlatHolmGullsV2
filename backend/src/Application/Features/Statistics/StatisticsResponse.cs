namespace Application.Features.Statistics;

public sealed record StatisticsResponse(
    IReadOnlyList<YearCountDto> SightingsByYear,
    IReadOnlyList<CountryCountDto> VisitorCountries,
    IReadOnlyList<OldestBirdDto> OldestLivingBirds);

public sealed record YearCountDto(int Year, int Sightings);

public sealed record CountryCountDto(string Country, int Visitors);

public sealed record OldestBirdDto(string Ring, string ColourRingCode, string ColourRingColour, int RingedYear, int YearsSinceRinging);
