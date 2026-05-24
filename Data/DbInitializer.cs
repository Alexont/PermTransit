using Bogus;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PermTransit.Models.Entities;
using PermTransit.Models.Enums;
using Route = PermTransit.Models.Entities.Route;

namespace PermTransit.Data;

/// <summary>
/// Заполнение БД демо-данными при первом запуске приложения.
/// Идемпотентно: повторные запуски не дублируют данные.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        // 1. Применяем все ожидающие миграции (на случай свежей БД)
        await db.Database.MigrateAsync();

        // 2. Роли — всегда проверяем
        await SeedRolesAsync(roleManager);

        // 3. Если БД уже заполнена — выходим (проверяем по Carriers)
        if (await db.Carriers.AnyAsync())
            return;

        // 4. Заполнение в правильном порядке (соблюдая зависимости FK)
        var carriers = await SeedCarriersAsync(db);
        var brands = await SeedVehicleBrandsAsync(db);
        var models = await SeedVehicleModelsAsync(db, brands);
        var vehicles = await SeedVehiclesAsync(db, models, carriers);
        var (driverUsers, adminUsers) = await SeedUsersAsync(userManager, carriers);
        var drivers = await SeedDriversAsync(db, driverUsers, carriers);
        await SeedDriverVehicleAssignmentsAsync(db, drivers, vehicles);
        var routes = await SeedRoutesAsync(db, carriers);
        await SeedRouteStopsAsync(db, routes);
        var trips = await SeedTripsAsync(db, routes, vehicles, drivers, adminUsers);
        await SeedRefuelingsAsync(db, vehicles, drivers, trips);
    }

    // ========== ROLES ==========
    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var roleName in UserRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new IdentityRole(roleName));
        }
    }

    // ========== CARRIERS ==========
    private static async Task<List<Carrier>> SeedCarriersAsync(ApplicationDbContext db)
    {
        var carriers = new List<Carrier>
        {
            new()
            {
                Name = "Муниципальное унитарное предприятие «Пермгорэлектротранс»",
                ShortName = "Пермгорэлектротранс",
                Inn = "590300000001",
                Kpp = "590301001",
                Address = "г. Пермь, ул. Ленина, д. 53",
                DirectorName = "Иванов Сергей Петрович",
                Phone = "+7 (342) 212-34-56",
                Email = "info@permgortrans.ru",
                ContractNumber = "ДК-2025/001",
                ContractDate = new DateTime(2025, 1, 15, 0, 0, 0, DateTimeKind.Utc)
            },
            new()
            {
                Name = "ООО «Первая транспортная компания Перми»",
                ShortName = "Первая",
                Inn = "590400000002",
                Kpp = "590401001",
                Address = "г. Пермь, ул. Куйбышева, д. 14",
                DirectorName = "Петров Андрей Викторович",
                Phone = "+7 (342) 298-11-22",
                Email = "office@pervaya-perm.ru",
                ContractNumber = "ДК-2025/002",
                ContractDate = new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new()
            {
                Name = "ООО «Автосалют-Пермь»",
                ShortName = "Автосалют",
                Inn = "590500000003",
                Kpp = "590501001",
                Address = "г. Пермь, ул. Екатерининская, д. 98",
                DirectorName = "Сидоров Михаил Дмитриевич",
                Phone = "+7 (342) 259-77-88",
                Email = "contact@avtosalut.ru",
                ContractNumber = "ДК-2025/003",
                ContractDate = new DateTime(2025, 3, 10, 0, 0, 0, DateTimeKind.Utc)
            }
        };

        await db.Carriers.AddRangeAsync(carriers);
        await db.SaveChangesAsync();
        return carriers;
    }

    // ========== VEHICLE BRANDS ==========
    private static async Task<Dictionary<string, VehicleBrand>> SeedVehicleBrandsAsync(ApplicationDbContext db)
    {
        var brands = new List<VehicleBrand>
        {
            new() { Name = "ЛиАЗ", Country = "Россия" },
            new() { Name = "НефАЗ", Country = "Россия" },
            new() { Name = "МАЗ", Country = "Беларусь" },
            new() { Name = "ПАЗ", Country = "Россия" }
        };
        await db.VehicleBrands.AddRangeAsync(brands);
        await db.SaveChangesAsync();
        return brands.ToDictionary(b => b.Name);
    }

    // ========== VEHICLE MODELS ==========
    private static async Task<List<VehicleModel>> SeedVehicleModelsAsync(ApplicationDbContext db, Dictionary<string, VehicleBrand> brands)
    {
        var models = new List<VehicleModel>
        {
            new() { VehicleBrandId = brands["ЛиАЗ"].Id, Name = "5292.65", Capacity = 108, SeatsCount = 25, FuelType = FuelType.Diesel, NormConsumption = 35.0m },
            new() { VehicleBrandId = brands["ЛиАЗ"].Id, Name = "6213.65", Capacity = 160, SeatsCount = 40, FuelType = FuelType.Diesel, NormConsumption = 42.5m },
            new() { VehicleBrandId = brands["НефАЗ"].Id, Name = "5299-11-32", Capacity = 107, SeatsCount = 26, FuelType = FuelType.Gas, NormConsumption = 39.0m },
            new() { VehicleBrandId = brands["НефАЗ"].Id, Name = "5299-40-52", Capacity = 113, SeatsCount = 28, FuelType = FuelType.Gas, NormConsumption = 40.0m },
            new() { VehicleBrandId = brands["МАЗ"].Id, Name = "206", Capacity = 72, SeatsCount = 22, FuelType = FuelType.Diesel, NormConsumption = 28.0m },
            new() { VehicleBrandId = brands["МАЗ"].Id, Name = "203", Capacity = 100, SeatsCount = 28, FuelType = FuelType.Diesel, NormConsumption = 34.0m },
            new() { VehicleBrandId = brands["ПАЗ"].Id, Name = "3204", Capacity = 50, SeatsCount = 25, FuelType = FuelType.Diesel, NormConsumption = 22.0m },
            new() { VehicleBrandId = brands["ПАЗ"].Id, Name = "320435 «Vector Next»", Capacity = 60, SeatsCount = 22, FuelType = FuelType.Diesel, NormConsumption = 24.0m }
        };
        await db.VehicleModels.AddRangeAsync(models);
        await db.SaveChangesAsync();
        return models;
    }

    // ========== VEHICLES ==========
    private static async Task<List<Vehicle>> SeedVehiclesAsync(ApplicationDbContext db, List<VehicleModel> models, List<Carrier> carriers)
    {
        var faker = new Faker("ru");
        var vehicles = new List<Vehicle>();
        var letters = new[] { "А", "В", "Е", "К", "М", "Н", "О", "Р", "С", "Т", "У", "Х" };

        string MakePlate() =>
            $"{faker.PickRandom(letters)}{faker.Random.Int(100, 999)}{faker.PickRandom(letters)}{faker.PickRandom(letters)}59";

        for (int i = 0; i < 15; i++)
        {
            var model = faker.PickRandom(models);
            var carrier = faker.PickRandom(carriers);
            var year = faker.Random.Int(2015, 2024);

            vehicles.Add(new Vehicle
            {
                GarageNumber = $"{(i + 1001)}",
                LicensePlate = MakePlate(),
                Vin = faker.Random.AlphaNumeric(17).ToUpper(),
                VehicleModelId = model.Id,
                CarrierId = carrier.Id,
                ProductionYear = year,
                CommissionDate = new DateTime(year, faker.Random.Int(1, 12), faker.Random.Int(1, 28), 0, 0, 0, DateTimeKind.Utc),
                OdometerKm = faker.Random.Int(5000, 350000),
                StsNumber = $"59{faker.Random.Int(10, 99)} {faker.Random.Int(100000, 999999)}",
                InsuranceNumber = $"XXX {faker.Random.Int(1000000000, 1999999999)}",
                InsuranceExpiry = DateTime.UtcNow.AddDays(faker.Random.Int(10, 300)),
                TechInspectionExpiry = DateTime.UtcNow.AddDays(faker.Random.Int(10, 365)),
                Status = faker.Random.WeightedRandom(
                    new[] { VehicleStatus.Active, VehicleStatus.Repair, VehicleStatus.Decommissioned },
                    new[] { 0.85f, 0.12f, 0.03f })
            });
        }
        await db.Vehicles.AddRangeAsync(vehicles);
        await db.SaveChangesAsync();
        return vehicles;
    }

    // ========== USERS (Identity) ==========
    private static async Task<(List<ApplicationUser> drivers, List<ApplicationUser> admins)> SeedUsersAsync(
        UserManager<ApplicationUser> userManager,
        List<Carrier> carriers)
    {
        var drivers = new List<ApplicationUser>();
        var admins = new List<ApplicationUser>();
        var faker = new Faker("ru");

        // 4 фикс. тестовых аккаунта
        var admin = new ApplicationUser { UserName = "admin@perm.local", Email = "admin@perm.local", FullName = "Администратор Системы", EmailConfirmed = true };
        await userManager.CreateAsync(admin, "Admin123!");
        await userManager.AddToRoleAsync(admin, UserRoles.Administrator);
        admins.Add(admin);

        var dispatcher = new ApplicationUser { UserName = "dispatcher@perm.local", Email = "dispatcher@perm.local", FullName = "Диспетчеров Диспетчер Диспетчерович", EmailConfirmed = true };
        await userManager.CreateAsync(dispatcher, "Disp123!");
        await userManager.AddToRoleAsync(dispatcher, UserRoles.Dispatcher);
        admins.Add(dispatcher);

        var manager = new ApplicationUser { UserName = "manager@perm.local", Email = "manager@perm.local", FullName = "Руководителев Сергей Александрович", EmailConfirmed = true };
        await userManager.CreateAsync(manager, "Mngr123!");
        await userManager.AddToRoleAsync(manager, UserRoles.Manager);

        var mainDriver = new ApplicationUser { UserName = "driver@perm.local", Email = "driver@perm.local", FullName = "Иванов Иван Иванович", EmailConfirmed = true };
        await userManager.CreateAsync(mainDriver, "Driv123!");
        await userManager.AddToRoleAsync(mainDriver, UserRoles.Driver);
        drivers.Add(mainDriver);

        // 9 дополнительных водителей — жёстко заданные русские ФИО
        // с согласованием фамилии/имени/отчества по полу.
        var driverFullNames = new List<string>
        {
            // Мужские
            "Петров Дмитрий Сергеевич",
            "Сидоров Михаил Николаевич",
            "Смирнов Александр Владимирович",
            "Кузнецов Владимир Андреевич",
            "Попов Николай Викторович",
            "Васильев Евгений Павлович",
            "Новиков Андрей Юрьевич",
            "Фёдоров Сергей Валерьевич",
            "Морозов Олег Анатольевич",
            "Волков Виктор Борисович",
            "Лебедев Роман Михайлович",
            "Егоров Павел Олегович",
            "Степанов Илья Дмитриевич",
            "Николаев Максим Сергеевич",
            "Орлов Денис Иванович",
            // Женские
            "Иванова Елена Сергеевна",
            "Петрова Ольга Николаевна",
            "Смирнова Мария Александровна",
            "Кузнецова Татьяна Владимировна",
            "Попова Ирина Викторовна",
            "Васильева Наталья Павловна",
            "Новикова Светлана Михайловна",
            "Фёдорова Галина Андреевна",
            "Морозова Анна Дмитриевна",
            "Волкова Вера Ивановна"
        };
        var shuffled = driverFullNames.OrderBy(_ => faker.Random.Int()).Take(9).ToList();

        for (int i = 0; i < shuffled.Count; i++)
        {
            var email = $"driver{i + 2}@perm.local";
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = shuffled[i],
                EmailConfirmed = true
            };
            var result = await userManager.CreateAsync(user, "Driver123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, UserRoles.Driver);
                drivers.Add(user);
            }
        }

        return (drivers, admins);
    }

    // ========== DRIVERS ==========
    private static async Task<List<Driver>> SeedDriversAsync(ApplicationDbContext db, List<ApplicationUser> driverUsers, List<Carrier> carriers)
    {
        var faker = new Faker("ru");
        var drivers = new List<Driver>();

        for (int i = 0; i < driverUsers.Count; i++)
        {
            var user = driverUsers[i];
            var birth = faker.Date.Between(new DateTime(1965, 1, 1), new DateTime(1998, 12, 31));
            var hire = faker.Date.Between(new DateTime(2015, 1, 1), new DateTime(2024, 12, 31));

            drivers.Add(new Driver
            {
                UserId = user.Id,
                FullName = user.FullName,
                BirthDate = DateTime.SpecifyKind(birth, DateTimeKind.Utc),
                Phone = faker.Phone.PhoneNumber("+7 (9##) ###-##-##"),
                PersonnelNumber = $"Т-{(1000 + i):D4}",
                PassportNumber = $"5711 {faker.Random.Int(100000, 999999)}",
                LicenseNumber = $"59{(10 + i):D2} {faker.Random.Int(100000, 999999)}",
                LicenseCategory = "D",
                LicenseIssueDate = DateTime.SpecifyKind(hire.AddYears(-1), DateTimeKind.Utc),
                LicenseExpiryDate = DateTime.SpecifyKind(hire.AddYears(9), DateTimeKind.Utc),
                HireDate = DateTime.SpecifyKind(hire, DateTimeKind.Utc),
                Experience = DateTime.Now.Year - hire.Year,
                Status = faker.Random.WeightedRandom(
                    new[] { DriverStatus.Active, DriverStatus.OnVacation, DriverStatus.Sick },
                    new[] { 0.85f, 0.10f, 0.05f }),
                CarrierId = faker.PickRandom(carriers).Id
            });
        }

        await db.Drivers.AddRangeAsync(drivers);
        await db.SaveChangesAsync();
        return drivers;
    }

    // ========== DRIVER ↔ VEHICLE ASSIGNMENTS ==========
    private static async Task SeedDriverVehicleAssignmentsAsync(ApplicationDbContext db, List<Driver> drivers, List<Vehicle> vehicles)
    {
        var faker = new Faker("ru");
        var assignments = new List<DriverVehicleAssignment>();

        // Каждый водитель закреплён за 1-2 машинами
        foreach (var driver in drivers)
        {
            var vehiclesForDriver = faker.PickRandom(vehicles, faker.Random.Int(1, 2));
            bool isPrimary = true;
            foreach (var vehicle in vehiclesForDriver)
            {
                assignments.Add(new DriverVehicleAssignment
                {
                    DriverId = driver.Id,
                    VehicleId = vehicle.Id,
                    AssignedFrom = DateTime.SpecifyKind(driver.HireDate.AddMonths(1), DateTimeKind.Utc),
                    AssignedTo = null,
                    IsPrimary = isPrimary,
                    Notes = isPrimary ? "Основная машина" : "Резервная"
                });
                isPrimary = false;
            }
        }
        await db.DriverVehicleAssignments.AddRangeAsync(assignments);
        await db.SaveChangesAsync();
    }

    // ========== ROUTES ==========
    private static async Task<List<Route>> SeedRoutesAsync(ApplicationDbContext db, List<Carrier> carriers)
    {
        var faker = new Faker("ru");
        // Актуальная маршрутная сеть Перми после транспортной реформы.
        var routes = new List<Route>
        {
            new()
            {
                Number = "1",
                Name = "Пермь-II — Садовый",
                Type = RouteType.City,
                StartPoint = "Ж/д вокзал «Пермь-II»",
                EndPoint = "мкр. Садовый",
                LengthKm = 11.2m,
                EstimatedDurationMin = 40,
                BaseFare = 35.00m,
                IsActive = true,
                CarrierId = carriers[0].Id
            },
            new()
            {
                Number = "16",
                Name = "Владимирский — Запруд",
                Type = RouteType.City,
                StartPoint = "мкр. Владимирский",
                EndPoint = "мкр. Запруд",
                LengthKm = 15.8m,
                EstimatedDurationMin = 55,
                BaseFare = 35.00m,
                IsActive = true,
                CarrierId = carriers[1].Id
            },
            new()
            {
                Number = "36",
                Name = "Мильчакова — Вышка-1",
                Type = RouteType.City,
                StartPoint = "ул. Мильчакова",
                EndPoint = "мкр. Вышка-1",
                LengthKm = 13.5m,
                EstimatedDurationMin = 50,
                BaseFare = 35.00m,
                IsActive = true,
                CarrierId = carriers[0].Id
            },
            new()
            {
                Number = "50",
                Name = "Пермь-II — Крохалева",
                Type = RouteType.City,
                StartPoint = "Ж/д вокзал «Пермь-II»",
                EndPoint = "мкр. Крохалева",
                LengthKm = 7.8m,
                EstimatedDurationMin = 30,
                BaseFare = 35.00m,
                IsActive = true,
                CarrierId = carriers[2].Id
            },
            new()
            {
                Number = "77",
                Name = "Мильчакова — Лёвшино",
                Type = RouteType.City,
                StartPoint = "ул. Мильчакова",
                EndPoint = "мкр. Лёвшино",
                LengthKm = 24.5m,
                EstimatedDurationMin = 75,
                BaseFare = 35.00m,
                IsActive = true,
                CarrierId = carriers[1].Id
            }
        };

        await db.Routes.AddRangeAsync(routes);
        await db.SaveChangesAsync();
        return routes;
    }

    // ========== ROUTE STOPS ==========
    private static async Task SeedRouteStopsAsync(ApplicationDbContext db, List<Route> routes)
    {
        // Реальные координаты остановок актуальных маршрутов Перми.
        var routeStopsData = new Dictionary<string, List<(string Name, decimal Lat, decimal Lng)>>
        {
            // Маршрут 1: Пермь-II — Садовый
            ["1"] = new()
            {
                ("Ж/д вокзал «Пермь-II»", 58.0016m, 56.2379m),
                ("ул. Хохрякова", 58.0028m, 56.2285m),
                ("ул. Плеханова", 58.0064m, 56.2201m),
                ("ул. Борчанинова", 58.0105m, 56.2238m),
                ("ул. Пушкина", 58.0135m, 56.2325m),
                ("Кинотеатр «Октябрь»", 58.0076m, 56.2427m),
                ("Комсомольская площадь", 57.9996m, 56.2559m),
                ("Площадь Карла Маркса", 57.9922m, 56.2662m),
                ("ул. Чернышевского", 57.9961m, 56.2730m),
                ("Авторадио", 58.0035m, 56.2825m),
                ("Бульвар Гагарина", 58.0055m, 56.2901m),
                ("ул. Уинская", 58.0041m, 56.2982m),
                ("мкр. Садовый", 58.0045m, 56.3051m)
            },
            // Маршрут 16: Владимирский — Запруд
            ["16"] = new()
            {
                ("мкр. Владимирский", 57.9676m, 56.2752m),
                ("ул. Коломенская", 57.9712m, 56.2810m),
                ("ул. Холмогорская", 57.9751m, 56.2855m),
                ("мкр. Юбилейный", 57.9805m, 56.2915m),
                ("ул. Старцева", 57.9950m, 56.2870m),
                ("Авторадио", 58.0035m, 56.2825m),
                ("Площадь Дружбы", 58.0140m, 56.2905m),
                ("ул. Лебедева", 58.0195m, 56.2940m),
                ("ДК «Молот»", 58.0225m, 56.2965m),
                ("Рабочий посёлок", 58.0267m, 56.2982m),
                ("Площадь Восстания", 58.0375m, 56.3150m),
                ("Кондитерская фабрика", 58.0410m, 56.3195m),
                ("мкр. Запруд", 58.0560m, 56.3350m)
            },
            // Маршрут 36: Мильчакова — Вышка-1
            ["36"] = new()
            {
                ("ул. Мильчакова", 57.9950m, 56.2215m),
                ("Автовокзал", 58.0084m, 56.2393m),
                ("Стадион «Динамо»", 58.0090m, 56.2465m),
                ("Дворец спорта «Орлёнок»", 58.0035m, 56.2520m),
                ("Комсомольская площадь", 57.9996m, 56.2559m),
                ("Площадь Карла Маркса", 57.9922m, 56.2662m),
                ("ул. Макаренко", 58.0105m, 56.2855m),
                ("Площадь Дружбы", 58.0140m, 56.2905m),
                ("ДК «Молот»", 58.0225m, 56.2965m),
                ("Площадь Восстания", 58.0375m, 56.3150m),
                ("Язовая", 58.0565m, 56.3530m),
                ("Балмошная", 58.0630m, 56.3565m),
                ("мкр. Вышка-1", 58.0495m, 56.3525m)
            },
            // Маршрут 50: Пермь-II — Крохалева
            ["50"] = new()
            {
                ("Ж/д вокзал «Пермь-II»", 58.0016m, 56.2379m),
                ("ул. Плеханова", 58.0064m, 56.2201m),
                ("ул. Борчанинова", 58.0105m, 56.2238m),
                ("ул. Попова", 58.0118m, 56.2205m),
                ("ЦУМ", 58.0122m, 56.2374m),
                ("Кинотеатр «Кристалл»", 58.0038m, 56.2501m),
                ("Комсомольская площадь", 57.9996m, 56.2559m),
                ("Строительный факультет", 57.9905m, 56.2555m),
                ("Муниципальный дворец культуры", 57.9845m, 56.2550m),
                ("ул. Обвинская", 57.9715m, 56.2560m),
                ("ул. Лодыгина", 57.9655m, 56.2568m),
                ("мкр. Крохалева", 57.9620m, 56.2625m)
            },
            // Маршрут 77: Мильчакова — Лёвшино
            ["77"] = new()
            {
                ("ул. Мильчакова", 57.9950m, 56.2215m),
                ("Автовокзал", 58.0084m, 56.2393m),
                ("ул. Сибирская", 58.0125m, 56.2515m),
                ("Разгуляй", 58.0160m, 56.2580m),
                ("Цирк", 58.0175m, 56.2825m),
                ("ДК им. Ленина", 58.0215m, 56.2890m),
                ("Рабочий посёлок", 58.0267m, 56.2982m),
                ("Площадь Восстания", 58.0375m, 56.3150m),
                ("Язовая", 58.0565m, 56.3530m),
                ("ул. Целинная", 58.0830m, 56.3800m),
                ("мкр. Кислотные дачи", 58.1065m, 56.3900m),
                ("ул. Академика Веденеева", 58.1130m, 56.4000m),
                ("НПО «Искра»", 58.1145m, 56.4050m),
                ("мкр. Лёвшино", 58.1215m, 56.4150m)
            }
        };

        var stops = new List<RouteStop>();
        foreach (var route in routes)
        {
            var data = routeStopsData[route.Number];
            int order = 1;
            int i = 0;
            foreach (var stop in data)
            {
                var fraction = data.Count > 1 ? (double)i / (data.Count - 1) : 0;
                stops.Add(new RouteStop
                {
                    RouteId = route.Id,
                    Name = stop.Name,
                    OrderIndex = order++,
                    Latitude = stop.Lat,
                    Longitude = stop.Lng,
                    EstArrivalFromStartMin = (int)(route.EstimatedDurationMin * fraction)
                });
                i++;
            }
        }
        await db.RouteStops.AddRangeAsync(stops);
        await db.SaveChangesAsync();
    }

    // ========== TRIPS ==========
    private static async Task<List<Trip>> SeedTripsAsync(
        ApplicationDbContext db,
        List<Route> routes,
        List<Vehicle> vehicles,
        List<Driver> drivers,
        List<ApplicationUser> admins)
    {
        var faker = new Faker("ru");
        var trips = new List<Trip>();
        var activeVehicles = vehicles.Where(v => v.Status == VehicleStatus.Active).ToList();
        var activeDrivers = drivers.Where(d => d.Status == DriverStatus.Active).ToList();
        if (activeVehicles.Count == 0 || activeDrivers.Count == 0) return trips;

        var now = DateTime.UtcNow;
        var dispatcher = admins.FirstOrDefault(a => a.Email == "dispatcher@perm.local") ?? admins[0];

        int tripCounter = 1;
        // Рейсы за прошлую + текущую неделю: по 10-15 рейсов в день на маршрут
        for (int dayOffset = -7; dayOffset <= 7; dayOffset++)
        {
            var day = now.Date.AddDays(dayOffset);
            foreach (var route in routes)
            {
                // 3-4 рейса на маршрут в день (чтобы не перегружать)
                int tripsPerDay = faker.Random.Int(3, 4);
                for (int t = 0; t < tripsPerDay; t++)
                {
                    var startHour = faker.Random.Int(6, 20);
                    var startMin = faker.Random.Int(0, 55);
                    var plannedStart = DateTime.SpecifyKind(day.AddHours(startHour).AddMinutes(startMin), DateTimeKind.Utc);
                    var plannedEnd = plannedStart.AddMinutes(route.EstimatedDurationMin);

                    TripStatus status;
                    DateTime? actualStart = null, actualEnd = null;
                    decimal distance = 0;

                    if (dayOffset < -1)
                    {
                        // Прошлые рейсы — Completed или Cancelled
                        status = faker.Random.WeightedRandom(
                            new[] { TripStatus.Completed, TripStatus.Cancelled },
                            new[] { 0.92f, 0.08f });
                        if (status == TripStatus.Completed)
                        {
                            actualStart = plannedStart.AddMinutes(faker.Random.Int(-3, 5));
                            actualEnd = plannedEnd.AddMinutes(faker.Random.Int(-5, 10));
                            distance = route.LengthKm + (decimal)(faker.Random.Double(-0.5, 1.5));
                        }
                    }
                    else if (dayOffset == 0 && plannedStart <= now && plannedEnd >= now)
                    {
                        // Прямо сейчас идёт
                        status = TripStatus.InProgress;
                        actualStart = plannedStart.AddMinutes(faker.Random.Int(-2, 3));
                    }
                    else if (dayOffset == 0 && plannedEnd < now)
                    {
                        status = TripStatus.Completed;
                        actualStart = plannedStart.AddMinutes(faker.Random.Int(-3, 5));
                        actualEnd = plannedEnd.AddMinutes(faker.Random.Int(-5, 10));
                        distance = route.LengthKm + (decimal)(faker.Random.Double(-0.5, 1.5));
                    }
                    else
                    {
                        // Будущие рейсы — Planned
                        status = TripStatus.Planned;
                    }

                    var vehicle = faker.PickRandom(activeVehicles);
                    var driver = faker.PickRandom(activeDrivers);

                    trips.Add(new Trip
                    {
                        TripNumber = $"РЕЙС-{DateTime.UtcNow.Year}-{tripCounter++:D5}",
                        RouteId = route.Id,
                        VehicleId = vehicle.Id,
                        DriverId = driver.Id,
                        PlannedStartAt = plannedStart,
                        PlannedEndAt = plannedEnd,
                        ActualStartAt = actualStart,
                        ActualEndAt = actualEnd,
                        Status = status,
                        Distance = Math.Round(distance, 2),
                        Notes = status == TripStatus.Cancelled ? "Отменено по техническим причинам" : null,
                        CreatedByUserId = dispatcher.Id
                    });
                }
            }
        }

        await db.Trips.AddRangeAsync(trips);
        await db.SaveChangesAsync();
        return trips;
    }

    // ========== REFUELINGS ==========
    private static async Task SeedRefuelingsAsync(ApplicationDbContext db, List<Vehicle> vehicles, List<Driver> drivers, List<Trip> trips)
    {
        var faker = new Faker("ru");
        var refuelings = new List<Refueling>();
        var stations = new[] { "АЗС «Лукойл» №12", "АЗС «Газпромнефть» №7", "АЗС «Роснефть» №3", "АЗС «Татнефть» №5", "АЗС «Лукойл» №8" };
        var completedTrips = trips.Where(t => t.Status == TripStatus.Completed).ToList();

        if (completedTrips.Count == 0)
            return;

        // ~40 заправок
        for (int i = 0; i < 40; i++)
        {
            var trip = faker.PickRandom(completedTrips);
            var liters = faker.Random.Decimal(80, 220);
            var price = faker.Random.Decimal(58, 68);
            refuelings.Add(new Refueling
            {
                VehicleId = trip.VehicleId,
                DriverId = trip.DriverId,
                TripId = trip.Id,
                StationName = faker.PickRandom(stations),
                RefueledAt = DateTime.SpecifyKind(
                    trip.ActualEndAt?.AddMinutes(faker.Random.Int(5, 120)) ?? trip.PlannedEndAt,
                    DateTimeKind.Utc),
                Liters = Math.Round(liters, 2),
                PricePerLiter = Math.Round(price, 2),
                TotalCost = Math.Round(liters * price, 2),
                OdometerKm = faker.Random.Int(10000, 400000)
            });
        }
        await db.Refuelings.AddRangeAsync(refuelings);
        await db.SaveChangesAsync();
    }
}
