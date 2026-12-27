using backend.Entities;
using backend.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Reflection.Emit;
using System.Text.RegularExpressions;

namespace backend.Data;

public class ForumDbContext(DbContextOptions<ForumDbContext> options) : DbContext(options)
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<SanctionType> SanctionTypes => Set<SanctionType>();
    public DbSet<UserSanction> UserSanctions => Set<UserSanction>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<PostTag> PostTags => Set<PostTag>();
    public DbSet<PostRating> PostRatings => Set<PostRating>();
    public DbSet<CommentRating> CommentRatings => Set<CommentRating>();
    public DbSet<TwoFactorCode> TwoFactorCodes => Set<TwoFactorCode>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();
    public DbSet<Report> Reports => Set<Report>();

    private const string Now = "CURRENT_TIMESTAMP";

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Role>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();

            e.HasData(
                new Role { Id = Role.UserId, Name = "user" },
                new Role { Id = Role.ModeratorId, Name = "moderator" },
                new Role { Id = Role.AdminId, Name = "admin" });
        });

        b.Entity<User>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Username).HasMaxLength(30).IsRequired();
            e.Property(x => x.Email).HasMaxLength(255).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(72).IsRequired();
            e.Property(x => x.AvatarFilename).HasMaxLength(100);
            e.Property(x => x.Bio).HasMaxLength(2000);
            e.Property(x => x.TwoFactorEnabled).HasDefaultValue(false);
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);

            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();

            e.HasOne(x => x.Role).WithMany(r => r.Users)
                .HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SanctionType>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_SanctionTypes_Kind", "\"Kind\" IN ('MUTE', 'BAN')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.Property(x => x.Kind)
                .HasMaxLength(10)
                .HasConversion(
                    v => v.ToString().ToUpperInvariant(),
                    v => Enum.Parse<SanctionKind>(v, true));
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<UserSanction>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();

            e.HasIndex(x => new { x.UserId, x.ExpiresAt });

            e.HasOne(x => x.User).WithMany(u => u.SanctionsReceived)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.IssuedBy).WithMany(u => u.SanctionsIssued)
                .HasForeignKey(x => x.IssuedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SanctionType).WithMany(s => s.Sanctions)
                .HasForeignKey(x => x.SanctionTypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RevokedBy).WithMany()
                .HasForeignKey(x => x.RevokedById).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Category>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.SortOrder).HasDefaultValue(0);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<Post>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Content).IsRequired();
            e.Property(x => x.IsPinned).HasDefaultValue(false);
            e.Property(x => x.IsLocked).HasDefaultValue(false);
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);

            e.HasIndex(x => new { x.CategoryId, x.CreatedAt });
            e.HasIndex(x => x.AuthorId);

            e.HasOne(x => x.Category).WithMany(c => c.Posts)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Author).WithMany(u => u.Posts)
                .HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DeletedBy).WithMany()
                .HasForeignKey(x => x.DeletedById).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Comment>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Content).IsRequired();
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);

            e.HasIndex(x => new { x.PostId, x.CreatedAt });
            e.HasIndex(x => x.AuthorId);

            e.HasOne(x => x.Post).WithMany(p => p.Comments)
                .HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Author).WithMany(u => u.Comments)
                .HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DeletedBy).WithMany()
                .HasForeignKey(x => x.DeletedById).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Tag>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<PostTag>(e =>
        {
            e.HasKey(x => new { x.PostId, x.TagId });

            e.HasOne(x => x.Post).WithMany(p => p.PostTags)
                .HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Tag).WithMany(t => t.PostTags)
                .HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PostRating>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_PostRatings_Value", "\"Value\" IN (1, -1)"));
            e.HasKey(x => new { x.PostId, x.UserId });
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);

            e.HasOne(x => x.Post).WithMany(p => p.Ratings)
                .HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CommentRating>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_CommentRatings_Value", "\"Value\" IN (1, -1)"));
            e.HasKey(x => new { x.CommentId, x.UserId });
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);

            e.HasOne(x => x.Comment).WithMany(c => c.Ratings)
                .HasForeignKey(x => x.CommentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<TwoFactorCode>(e =>
        {
            var purposes = string.Join(", ", Enum.GetNames<TwoFactorPurpose>().Select(v => $"'{v}'"));
            e.ToTable(t => t.HasCheckConstraint("CK_TwoFactorCodes_Purpose", $"\"Purpose\" IN ({purposes})"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(30)
                .HasDefaultValue(TwoFactorPurpose.Login);
            e.Property(x => x.Target).HasMaxLength(255);
            e.Property(x => x.CodeHash).HasMaxLength(72).IsRequired();
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);
            e.Property(x => x.FailedAttempts).HasDefaultValue((short)0);

            e.HasIndex(x => new { x.UserId, x.ExpiresAt });

            e.HasOne(x => x.User).WithMany(u => u.TwoFactorCodes)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<UserSession>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Jti).HasMaxLength(64).IsRequired();
            e.Property(x => x.RefreshTokenHash).HasMaxLength(72).IsRequired();

            e.HasIndex(x => x.Jti).IsUnique();
            e.HasIndex(x => x.UserId);

            e.HasOne(x => x.User).WithMany(u => u.Sessions)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SecurityEvent>(e =>
        {
            var allowed = string.Join(", ", SecurityEventTypes.All.Select(v => $"'{v}'"));
            e.ToTable(t => t.HasCheckConstraint("CK_SecurityEvents_EventType", $"\"EventType\" IN ({allowed})"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Identifier).HasMaxLength(255);
            e.Property(x => x.EventType).HasMaxLength(30).IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(45).IsRequired();
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);

            e.HasIndex(x => new { x.IpAddress, x.CreatedAt });
            e.HasIndex(x => new { x.UserId, x.CreatedAt });

            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Report>(r =>
        {
            r.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
            r.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            r.Property(x => x.Description).HasMaxLength(1000);

            r.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.ReviewedBy).WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
            r.HasOne(x => x.Comment).WithMany().HasForeignKey(x => x.CommentId).OnDelete(DeleteBehavior.Cascade);

            // jeden użytkownik nie zgłosi tej samej treści dwa razy
            r.HasIndex(x => new { x.ReporterId, x.PostId }).IsUnique().HasFilter("\"PostId\" IS NOT NULL");
            r.HasIndex(x => new { x.ReporterId, x.CommentId }).IsUnique().HasFilter("\"CommentId\" IS NOT NULL");
        });
    }
}