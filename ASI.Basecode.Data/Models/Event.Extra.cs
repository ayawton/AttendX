using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ASI.Basecode.Data.Models;

/// <summary>
/// Columns added in Step 4 (dbo.events.category / agenda).
/// Kept in a separate partial file so the scaffolded Event.cs and AttendxDbContext.cs stay untouched.
/// </summary>
public partial class Event
{
    /// <summary>"What to expect" items, one per line.</summary>
    [Column("agenda")]
    public string Agenda { get; set; }
}
