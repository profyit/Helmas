namespace FieldEventManagement.Backend.Persistence;

/// Identity role names together with the normalized form stored by Identity, so
/// authorization checks, role seeding and normalized role queries share one owner.
public static class IdentityRoles
{
    public const string Dispatcher = "Dispatcher";
    public const string Technician = "Technician";

    public static class Normalized
    {
        public const string Dispatcher = "DISPATCHER";
        public const string Technician = "TECHNICIAN";
    }
}
