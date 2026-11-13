using ASI.Basecode.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace ASI.Basecode.Data;

/// <summary>
/// Account-recovery tables added without touching the scaffolded context.
/// </summary>
public partial class AttendxDbContext
{
    public virtual DbSet<SecurityQuestion> SecurityQuestions { get; set; }

    public virtual DbSet<AccountSecurityAnswer> AccountSecurityAnswers { get; set; }

    public virtual DbSet<PasswordResetRequest> PasswordResetRequests { get; set; }

    public virtual DbSet<PasswordResetAttempt> PasswordResetAttempts { get; set; }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SecurityQuestion>(entity =>
        {
            entity.ToTable("security_questions");

            entity.HasIndex(e => e.Code, "UQ_security_questions_code").IsUnique();
            entity.HasIndex(e => new { e.IsActive, e.SortOrder }, "IX_security_questions_active_sort");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .IsRequired()
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("code");
            entity.Property(e => e.QuestionText)
                .IsRequired()
                .HasMaxLength(255)
                .HasColumnName("question_text");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.CreatedTime).HasColumnName("created_time");
            entity.Property(e => e.UpdatedTime).HasColumnName("updated_time");
        });

        modelBuilder.Entity<AccountSecurityAnswer>(entity =>
        {
            entity.ToTable("account_security_answers");

            entity.HasIndex(e => new { e.AccountType, e.UserId }, "IX_account_security_answers_user");
            entity.HasIndex(e => new { e.AccountType, e.OrganizationId }, "IX_account_security_answers_org");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AccountType)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("account_type");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.OrganizationId).HasColumnName("organization_id");
            entity.Property(e => e.QuestionId).HasColumnName("question_id");
            entity.Property(e => e.AnswerHash)
                .IsRequired()
                .HasMaxLength(255)
                .HasColumnName("answer_hash");
            entity.Property(e => e.Position).HasColumnName("position");
            entity.Property(e => e.IsTemporary)
                .HasDefaultValue(false)
                .HasColumnName("is_temporary");
            entity.Property(e => e.CreatedTime).HasColumnName("created_time");
            entity.Property(e => e.UpdatedTime).HasColumnName("updated_time");

            entity.HasOne(e => e.Question)
                .WithMany(q => q.Answers)
                .HasForeignKey(e => e.QuestionId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_account_security_answers_question");

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_account_security_answers_user");

            entity.HasOne(e => e.Organization)
                .WithMany()
                .HasForeignKey(e => e.OrganizationId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_account_security_answers_organization");
        });

        modelBuilder.Entity<PasswordResetRequest>(entity =>
        {
            entity.ToTable("password_reset_requests");

            entity.HasIndex(e => e.ReferenceCode, "UQ_password_reset_requests_reference").IsUnique();
            entity.HasIndex(e => new { e.Status, e.RequestedTime }, "IX_password_reset_requests_status");
            entity.HasIndex(e => new { e.AccountType, e.UserId }, "IX_password_reset_requests_user");
            entity.HasIndex(e => new { e.AccountType, e.OrganizationId }, "IX_password_reset_requests_org");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AccountType)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("account_type");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.OrganizationId).HasColumnName("organization_id");
            entity.Property(e => e.ProposedPassword)
                .IsRequired()
                .HasMaxLength(255)
                .HasColumnName("proposed_password");
            entity.Property(e => e.QuestionsVerified)
                .HasDefaultValue(false)
                .HasColumnName("questions_verified");
            entity.Property(e => e.ReferenceCode)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("reference_code");
            entity.Property(e => e.Status)
                .IsRequired()
                .HasMaxLength(20)
                .HasDefaultValue("Pending")
                .HasColumnName("status");
            entity.Property(e => e.RequestNote)
                .HasMaxLength(500)
                .HasColumnName("request_note");
            entity.Property(e => e.RequestedTime).HasColumnName("requested_time");
            entity.Property(e => e.ExpiresTime).HasColumnName("expires_time");
            entity.Property(e => e.ReviewedBy).HasColumnName("reviewed_by");
            entity.Property(e => e.ReviewedTime).HasColumnName("reviewed_time");
            entity.Property(e => e.ReviewNote)
                .HasMaxLength(500)
                .HasColumnName("review_note");
            entity.Property(e => e.CreatedTime).HasColumnName("created_time");
            entity.Property(e => e.UpdatedTime).HasColumnName("updated_time");

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_password_reset_requests_user");

            entity.HasOne(e => e.Organization)
                .WithMany()
                .HasForeignKey(e => e.OrganizationId)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_password_reset_requests_organization");

            entity.HasOne(e => e.ReviewedByNavigation)
                .WithMany()
                .HasForeignKey(e => e.ReviewedBy)
                .OnDelete(DeleteBehavior.NoAction)
                .HasConstraintName("FK_password_reset_requests_reviewer");
        });

        modelBuilder.Entity<PasswordResetAttempt>(entity =>
        {
            entity.ToTable("password_reset_attempts");

            entity.HasIndex(e => new { e.AccountType, e.UserId, e.OrganizationId }, "UQ_password_reset_attempts_account")
                .IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AccountType)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("account_type");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.OrganizationId).HasColumnName("organization_id");
            entity.Property(e => e.FailedCount).HasColumnName("failed_count");
            entity.Property(e => e.LockedUntil).HasColumnName("locked_until");
            entity.Property(e => e.UpdatedTime).HasColumnName("updated_time");
        });
    }
}
