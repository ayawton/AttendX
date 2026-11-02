using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ASI.Basecode.Data.Models;

/// <summary>
/// Profile columns added in Step 4 (dbo.users.phone_number / academic_program / avatar_url).
/// Kept in a separate partial file so the scaffolded User.cs and AttendxDbContext.cs stay untouched.
/// </summary>
public partial class User
{
    [Column("phone_number")]
    [StringLength(30)]
    public string PhoneNumber { get; set; }

    [Column("academic_program")]
    [StringLength(100)]
    public string AcademicProgram { get; set; }

    [Column("avatar_url")]
    [StringLength(255)]
    public string AvatarUrl { get; set; }
}
