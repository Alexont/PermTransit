using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PermTransit.Models.Entities;
// Alias разрешает конфликт: есть Microsoft.AspNetCore.Routing.Route
using Route = PermTransit.Models.Entities.Route;

namespace PermTransit.Data;

/// <summary>
/// Контекст базы данных. Наследует IdentityDbContext для интеграции Identity
/// (таблицы AspNetUsers, AspNetRoles и связанные). Содержит DbSet на все 10
/// доменных сущностей.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // Справочники
    public DbSet<Carrier> Carriers => Set<Carrier>();
    public DbSet<VehicleBrand> VehicleBrands => Set<VehicleBrand>();
    public DbSet<VehicleModel> VehicleModels => Set<VehicleModel>();

    // Основные сущности
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<Route> Routes => Set<Route>();
    public DbSet<RouteStop> RouteStops => Set<RouteStop>();
    public DbSet<Trip> Trips => Set<Trip>();

    // Связующие / операции
    public DbSet<DriverVehicleAssignment> DriverVehicleAssignments => Set<DriverVehicleAssignment>();
    public DbSet<Refueling> Refuelings => Set<Refueling>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // ============ Carrier ============
        builder.Entity<Carrier>(e =>
        {
            e.HasIndex(x => x.Inn).IsUnique();
            e.HasIndex(x => x.ShortName);
        });

        // ============ VehicleBrand ============
        builder.Entity<VehicleBrand>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
        });

        // ============ VehicleModel ============
        builder.Entity<VehicleModel>(e =>
        {
            e.HasOne(x => x.Brand)
                .WithMany(b => b.Models)
                .HasForeignKey(x => x.VehicleBrandId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.VehicleBrandId, x.Name }).IsUnique();
        });

        // ============ Vehicle ============
        builder.Entity<Vehicle>(e =>
        {
            e.HasOne(x => x.Model)
                .WithMany(m => m.Vehicles)
                .HasForeignKey(x => x.VehicleModelId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Carrier)
                .WithMany(c => c.Vehicles)
                .HasForeignKey(x => x.CarrierId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.LicensePlate).IsUnique();
            e.HasIndex(x => x.GarageNumber).IsUnique();
            e.HasIndex(x => x.Status);
        });

        // ============ Driver ============
        builder.Entity<Driver>(e =>
        {
            // 1:1 Driver ↔ ApplicationUser
            e.HasOne(x => x.User)
                .WithOne(u => u.DriverProfile)
                .HasForeignKey<Driver>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Carrier)
                .WithMany(c => c.Drivers)
                .HasForeignKey(x => x.CarrierId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.LicenseNumber).IsUnique();
            e.HasIndex(x => x.Status);
        });

        // ============ DriverVehicleAssignment (M:N) ============
        builder.Entity<DriverVehicleAssignment>(e =>
        {
            e.HasOne(x => x.Driver)
                .WithMany(d => d.Assignments)
                .HasForeignKey(x => x.DriverId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Vehicle)
                .WithMany(v => v.Assignments)
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => new { x.DriverId, x.VehicleId, x.AssignedFrom });
        });

        // ============ Route ============
        builder.Entity<Route>(e =>
        {
            e.HasOne(x => x.Carrier)
                .WithMany(c => c.Routes)
                .HasForeignKey(x => x.CarrierId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.Number).IsUnique();
        });

        // ============ RouteStop ============
        builder.Entity<RouteStop>(e =>
        {
            e.HasOne(x => x.Route)
                .WithMany(r => r.Stops)
                .HasForeignKey(x => x.RouteId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => new { x.RouteId, x.OrderIndex });
        });

        // ============ Trip ============
        builder.Entity<Trip>(e =>
        {
            e.HasOne(x => x.Route)
                .WithMany(r => r.Trips)
                .HasForeignKey(x => x.RouteId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Vehicle)
                .WithMany(v => v.Trips)
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Driver)
                .WithMany(d => d.Trips)
                .HasForeignKey(x => x.DriverId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.CreatedBy)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasIndex(x => x.TripNumber).IsUnique();
            e.HasIndex(x => x.PlannedStartAt);
            e.HasIndex(x => x.Status);
        });

        // ============ Refueling ============
        builder.Entity<Refueling>(e =>
        {
            e.HasOne(x => x.Vehicle)
                .WithMany(v => v.Refuelings)
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Driver)
                .WithMany(d => d.Refuelings)
                .HasForeignKey(x => x.DriverId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Trip)
                .WithMany(t => t.Refuelings)
                .HasForeignKey(x => x.TripId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasIndex(x => x.RefueledAt);
        });

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                {
                    property.SetColumnType("timestamp with time zone");
                }
            }
        }
    }

    public override int SaveChanges()
    {
        NormalizeDateTimes();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        NormalizeDateTimes();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void NormalizeDateTimes()
    {
        var entries = ChangeTracker.Entries()
            .Where(e => e.Entity.GetType().Assembly == typeof(ApplicationDbContext).Assembly &&
                        (e.State == EntityState.Added || e.State == EntityState.Modified));

        foreach (var entry in entries)
        {
            var entity = entry.Entity;
            var properties = entity.GetType().GetProperties()
                .Where(p => p.PropertyType == typeof(DateTime) || p.PropertyType == typeof(DateTime?));

            foreach (var property in properties)
            {
                var value = property.GetValue(entity);
                if (value is DateTime dt && dt.Kind != DateTimeKind.Utc)
                {
                    property.SetValue(entity, DateTime.SpecifyKind(dt, DateTimeKind.Utc));
                }
            }
        }
    }
}