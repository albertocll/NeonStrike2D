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
    public DbSet<UserCharacterUpgrade> UserCharacterUpgrades => Set<UserCharacterUpgrade>();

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

        // Skins desbloqueadas (issue #115): una fila por jugador y skin; se borran con la cuenta.
        modelBuilder.Entity<UserSkin>().HasKey(s => new { s.UserId, s.SkinId });
        modelBuilder.Entity<UserSkin>().Property(s => s.SkinId).HasMaxLength(32);
        modelBuilder.Entity<UserSkin>()
            .HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Mejoras de stats (issue #202): una fila por jugador, personaje y stat; se borran con la
        // cuenta. El nivel es token de concurrencia, como el saldo de diamantes.
        modelBuilder.Entity<UserCharacterUpgrade>().HasKey(r => new { r.UserId, r.Character, r.Stat });
        modelBuilder.Entity<UserCharacterUpgrade>().Property(r => r.Character).HasMaxLength(32);
        modelBuilder.Entity<UserCharacterUpgrade>().Property(r => r.Stat).HasMaxLength(16);
        modelBuilder.Entity<UserCharacterUpgrade>().Property(r => r.Level).IsConcurrencyToken();
        modelBuilder.Entity<UserCharacterUpgrade>()
            .HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}