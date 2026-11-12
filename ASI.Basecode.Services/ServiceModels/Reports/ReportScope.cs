namespace ASI.Basecode.Services.ServiceModels.Reports
{
    /// <summary>
    /// Which events the signed-in account may see in reports.
    /// System Admin: every organization. Organization account or active org staff: their own organization only.
    /// Anyone else: nothing (IsAllowed = false).
    /// </summary>
    public class ReportScope
    {
        public bool IsAllowed { get; private set; }

        /// <summary>True for the System Administrator, who sees all organizations.</summary>
        public bool IsSystemWide { get; private set; }

        /// <summary>dbo.organizations.id; null when IsSystemWide or not allowed.</summary>
        public int? OrganizationId { get; private set; }

        public string OrganizationName { get; private set; }

        public static ReportScope SystemWide()
        {
            return new ReportScope { IsAllowed = true, IsSystemWide = true, OrganizationName = "All organizations" };
        }

        public static ReportScope ForOrganization(int organizationId, string organizationName)
        {
            return new ReportScope { IsAllowed = true, OrganizationId = organizationId, OrganizationName = organizationName };
        }

        public static ReportScope Denied()
        {
            return new ReportScope();
        }
    }
}
