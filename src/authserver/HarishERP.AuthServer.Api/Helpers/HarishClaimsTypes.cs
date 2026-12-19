namespace HarishERP.AuthServer.Helpers;

public static class HarishClaimsTypes
{
    public static List<string> ClaimsList { get; set; } = new List<string> { "Read", "Add", "Edit", "Delete", "Approve", "Export" };
}