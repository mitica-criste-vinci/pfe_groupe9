using Kineline.Api.Auth;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.ClosurePeriods;
using Kineline.Api.Features.Waitlists;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public static class WaitlistDemoSeeder
{
    private const string Coach = "Démo liste d’attente";
    private const string Preparing = Coach + " (préparation)";
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    public static async Task RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var auth = provider.GetRequiredService<IAuthService>();
        var users = new Dictionary<string, string>();
        foreach (var name in new[] { "Alice", "Ben", "Chloe", "David", "Emma" })
        {
            var email = name.ToLowerInvariant() + "@waitlist.example.test";
            if (!await db.Users.AnyAsync(u => u.NormalizedEmail == email.ToUpper(), ct))
            {
                var registration = await auth.RegisterAsync(new RegisterRequest
                {
                    FirstName = name, LastName = "Démo", BirthDate = new DateOnly(1995, 1, 1),
                    Address = "Adresse de démonstration", Email = email,
                    Password = DemoSeeder.Password, ConfirmPassword = DemoSeeder.Password
                });
                if (registration.Value is null && !registration.IsConflict)
                    throw new InvalidOperationException($"Impossible de créer le compte {email}.");
            }

            var login = await auth.LoginAsync(new LoginRequest { Email = email, Password = DemoSeeder.Password });
            users[name] = login.Value?.User.Id ?? throw new InvalidOperationException($"Connexion refusée pour {email}.");
        }

        var managerEmail = "gestion@waitlist.example.test";
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var manager = await userManager.FindByEmailAsync(managerEmail);
        const string managerId = "waitlist-demo-manager";
        if (manager is null)
        {
            manager = new ApplicationUser { Id = managerId, Email = managerEmail, UserName = managerEmail,
                FirstName = "Camille", LastName = "Démo", BirthDate = new DateOnly(1990, 1, 1),
                Address = "Adresse de démonstration", EmailConfirmed = true };
            EnsureSuccess(await userManager.CreateAsync(manager, DemoSeeder.Password));
        }
        if (manager.Id != managerId)
            throw new InvalidOperationException($"L’adresse de démonstration {managerEmail} est déjà utilisée.");
        var role = nameof(AppRole.Gestionnaire);
        if (!await userManager.IsInRoleAsync(manager, role))
            EnsureSuccess(await userManager.AddToRoleAsync(manager, role));

        // Services commit their own transactions. Keep the session marked as preparing
        // until all steps finish so a later run can resume an interrupted setup.
        await db.Database.OpenConnectionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_lock(17007, 287)", ct);
        try
        {
            var cutoff = DateTimeOffset.UtcNow + ReservationsService.BookingCutoff;
            var session = await db.Sessions.Where(s => (s.CoachName == Coach || s.CoachName == Preparing)
                    && s.StartsAtUtc > cutoff && s.Status == SessionStatus.Scheduled)
                .OrderBy(s => s.StartsAtUtc).FirstOrDefaultAsync(ct) ?? await CreateSession(db, ct);
            if (session.CoachName == Preparing)
            {
                await Populate(provider, db, session, users, ct);
                session.CoachName = Coach;
                await db.SaveChangesAsync(ct);
            }
            Console.WriteLine($"Aquabike · {TimeZoneInfo.ConvertTime(session.StartsAtUtc, Brussels):dd/MM/yyyy HH:mm} · /activites/aquabike/calendrier/{session.Id}/reserver");
            Console.WriteLine($"Mot de passe commun : {DemoSeeder.Password}");
            Console.WriteLine($"Gestionnaire : {managerEmail}");
            foreach (var name in users.Keys) Console.WriteLine(name.ToLowerInvariant() + "@waitlist.example.test");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock(17007, 287)", CancellationToken.None);
            await db.Database.CloseConnectionAsync();
        }
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Description)));
    }

    private static async Task<Session> CreateSession(ApplicationDbContext db, CancellationToken ct)
    {
        var activity = await db.Activities.SingleAsync(a => a.Name == "Aquabike" && a.IsActive, ct);
        var today = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Brussels).Date;
        for (var day = today.AddDays(1); day <= today.AddDays(90); day = day.AddDays(1))
        {
            if (day.DayOfWeek != DayOfWeek.Saturday || BelgianPublicHolidays.IsHoliday(DateOnly.FromDateTime(day))) continue;
            DateTimeOffset start = TimeZoneInfo.ConvertTimeToUtc(day.AddHours(16).AddMinutes(15), Brussels);
            var end = start.AddMinutes(45);
            if (await db.Sessions.AnyAsync(s => s.ActivityId == activity.Id && s.StartsAtUtc < end &&
                    s.StartsAtUtc.AddMinutes(s.DurationMinutes) > start, ct) ||
                await db.ClosurePeriods.AnyAsync(p => p.StartsAtUtc < end && p.EndsAtUtc > start &&
                    (p.ActivityIds == null || p.ActivityIds.Length == 0 || p.ActivityIds.Contains(activity.Id)), ct)) continue;

            var session = new Session { ActivityId = activity.Id, CoachName = Preparing, StartsAtUtc = start,
                DurationMinutes = 45, Capacity = 2, Status = SessionStatus.Scheduled };
            db.Sessions.Add(session);
            await db.SaveChangesAsync(ct);
            return session;
        }
        throw new InvalidOperationException("Aucune séance de démonstration disponible dans les 90 prochains jours.");
    }

    private static async Task Populate(IServiceProvider provider, ApplicationDbContext db, Session session,
        Dictionary<string, string> users, CancellationToken ct)
    {
        var reservations = provider.GetRequiredService<ReservationsService>();
        var waitlists = provider.GetRequiredService<IWaitlistsService>();
        var chloe = users["Chloe"];
        if (await SubscriptionChain.Probe(db, chloe, session.ActivityId, session.StartsAtUtc, 2, null, ct) is null)
        {
            var plan = await db.SubscriptionPlans.Where(p => p.ActivityId == session.ActivityId && p.IsActive &&
                    p.SecondaryActivityId == null && p.CreditsGranted == 10)
                .OrderByDescending(p => p.ValidityDays).FirstAsync(ct);
            var now = DateTimeOffset.UtcNow;
            db.ClientSubscriptions.Add(new ClientSubscription { UserId = chloe, SubscriptionPlanId = plan.Id,
                PurchasedAtUtc = now, StartsAtUtc = now, ExpiresAtUtc = now.AddDays(plan.ValidityDays),
                CreditsRemaining = plan.CreditsGranted, Status = SubscriptionStatuses.Active });
            await db.SaveChangesAsync(ct);
        }

        var alice = users["Alice"];
        if (!await db.Reservations.AnyAsync(r => r.SessionId == session.Id && r.UserId == alice, ct))
        {
            var result = await reservations.Create(new CreateReservationRequest { SessionId = session.Id,
                PartySize = 1, PaymentMethod = "Cash" }, alice, ct);
            if (result.Error != CreateReservationError.None) throw new InvalidOperationException($"Alice : {result.Error}");
        }

        var ben = users["Ben"];
        if (!await db.Reservations.AnyAsync(r => r.SessionId == session.Id && r.UserId == ben, ct))
        {
            await Join(ben, 1, "Cash");
            await using var promotion = provider.CreateAsyncScope();
            await promotion.ServiceProvider.GetRequiredService<ReservationsService>().PromoteNext(session.Id, ct);
            if (!await db.Reservations.AnyAsync(r => r.SessionId == session.Id && r.UserId == ben, ct))
                throw new InvalidOperationException("La réservation de Ben n’a pas été confirmée.");
        }

        await Join(chloe, 2, "Subscription");
        await Join(users["David"], 1, "Cash");
        var emma = users["Emma"];
        await Join(emma, 1, "Cash");
        var entry = (await waitlists.GetMine(emma, ct)).Single(e => e.SessionId == session.Id);
        if (!await waitlists.Cancel(emma, entry.Id, ct)) throw new InvalidOperationException("Annulation refusée pour Emma.");

        async Task Join(string userId, int size, string method)
        {
            var error = await waitlists.Join(userId, new JoinWaitlistRequest(session.Id, size, method), ct);
            if (error is not null) throw new InvalidOperationException(error);
        }
    }
}
