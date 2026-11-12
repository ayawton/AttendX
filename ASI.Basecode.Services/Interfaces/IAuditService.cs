namespace ASI.Basecode.Services.Interfaces
{
    /// <summary>
    /// Writes the audit trail. Logging is best-effort: a failed audit insert must never
    /// undo or block the business change that was already saved.
    /// </summary>
    public interface IAuditService
    {
        /// <summary>Records one action. Pass a null actor for system or organization-account actions.</summary>
        void Record(string module, string action, int recordId, string details, int? actorId, string actorLabel = null);

        /// <summary>Resolves the user behind a login ID (student number or email), then records the action.</summary>
        void RecordForLogin(string module, string action, int recordId, string details, string loginId, string actorLabel = null);

        /// <summary>dbo.users.id for a login ID, or null when the actor has no user row (organization account).</summary>
        int? ResolveActorId(string loginId);
    }
}
