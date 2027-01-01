using Microsoft.EntityFrameworkCore;
using NeonStrike2D.Backend.Api.Models;

namespace NeonStrike2D.Backend.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<GameSession> GameSessions => Set<GameSession>();
    public DbSet<GameResult> GameResults => Set<GameResult>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();
    public DbSet<UserSkin> UserSkins => Set<UserSkin>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<UserReport> UserReports => Set<UserReport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Una cuenta de Google, un solo usuario (issue #75). Admite nulos.
        modelBuilder.Entity<User>().HasIndex(u => u.GoogleSubject).IsUnique();

        // Dos cambios de saldo a la vez no se pisan (issue #201).
        modelBuilder.Entity<User>().Property(u => u.Diamonds).IsConcurrencyToken();

        // GameSession — relaciones con User
        modelBuilder.Entity<GameSession>()
            .HasOne(g => g.Player1)
            .WithMany()
            .HasForeignKey(g => g.Player1Id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<GameSession>()
            .HasOne(g => g.Player2)
            .WithMany()
            .HasForeignKey(g => g.Player2Id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<GameSession>()
            .HasOne(g => g.Winner)
            .WithMany()
            .HasForeignKey(g => g.WinnerId)
            .OnDelete(DeleteBehavior.Restrict);

        // GameResult — relaciones
        modelBuilder.Entity<GameResult>()
            .HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<GameResult>()
            .HasOne(r => r.GameSession)
            .WithMany()
            .HasForeignKey(r => r.GameSessionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Friendship>()
            .HasOne(f => f.Requester)
            .WithMany()
            .HasForeignKey(f => f.RequesterId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Friendship>()
            .HasOne(f => f.Addressee)
            .WithMany()
            .HasForeignKey(f => f.AddresseeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Códigos de recuperación de contraseña: se borran con la cuenta.
        modelBuilder.Entity<PasswordResetCode>()
            .HasOne(c => c.User)
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PasswordResetCode>().Property(c => c.EmailHash).HasMaxLength(64);
        modelBuilder.Entity<PasswordResetCode>().HasIndex(c => c.EmailHash);
        modelBuilder.Entity<PasswordResetCode>().HasIndex(c => c.ExpiresAt);

        // Bloqueos y reportes del chat (issue #209): se borran con cualquiera de las dos cuentas.
        modelBuilder.Entity<UserBlock>().HasKey(b => new { b.BlockerId, b.BlockedId });
        modelBuilder.Entity<UserBlock>()
            .HasOne(b => b.Blocker).WithMany().HasForeignKey(b => b.BlockerId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<UserBlock>()
            .HasOne(b => b.Blocked).WithMany().HasForeignKey(b => b.BlockedId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UserReport>().Property(r => r.Reason).HasMaxLength(32);
        modelBuilder.Entity<UserReport>().Property(r => r.Details).HasMaxLength(500);
        modelBuilder.Entity<UserReport>().HasIndex(r => new { r.Status, r.CreatedAt });
        modelBuilder.Entity<UserReport>().HasIndex(r => new { r.ReporterId, r.ReportedId, r.CreatedAt });
        modelBuilder.Entity<UserReport>()
            .HasOne(r => r.Reporter).WithMany().HasForeignKey(r => r.ReporterId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<UserReport>()
            .HasOne(r => r.Reported).WithMany().HasForeignKey(r => r.ReportedId)
            .OnDelete(DeleteBehavior.Cascade);

        // Skins desbloqueadas (issue #115): una fila por jugador y skin; se borran con la cuenta.
        modelBuilder.Entity<UserSkin>().HasKey(s => new { s.UserId, s.SkinId });
        modelBuilder.Entity<UserSkin>().Property(s => s.SkinId).HasMaxLength(32);
        modelBuilder.Entity<UserSkin>()
            .HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}