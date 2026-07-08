namespace Application.Features.Admin.Import;

public static class AgeDefiner
{
    public static string GetAge(string age)
    {
        return age.Trim() switch
        {
            "1" or "3" => "Chick",
            "9" or "10" or "11" or "12" or "13" or "14" or "15" or "16" => "Adult",
            "4" or "5" or "6" or "7" or "8" => "Sub-adult",
            _ => "Unknown",
        };
    }
}
