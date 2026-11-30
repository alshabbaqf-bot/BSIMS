using BSIMS.Models.Identity;
using BSIMS.Models.Reference;
using BSIMS.Models.Rules;
using BSIMS.Models.Rules.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Data.Seed;

/// <summary>
/// Seeds data that is better created at runtime than in a migration: roles, the first Admin user
/// (password hashed by Identity, credentials from configuration), allowed transitions and the
/// initial rule versions. Each step skips itself when its data already exists, so it is safe to
/// run on every start.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = services.GetRequiredService<IConfiguration>();

        await SeedRolesAsync(roleManager);
        var admin = await SeedAdminAsync(userManager, configuration);
        await SeedAllowedTransitionsAsync(db);
        await SeedRulesAsync(db, admin.Id);
    }

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var roleName in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }
    }

    private static async Task<ApplicationUser> SeedAdminAsync(
        UserManager<ApplicationUser> userManager, IConfiguration configuration)
    {
        var userName = configuration["Seed:AdminUserName"] ?? "admin";

        var existing = await userManager.FindByNameAsync(userName);
        if (existing is not null)
        {
            return existing;
        }

        var password = configuration["Seed:AdminPassword"]
            ?? throw new InvalidOperationException("Seed:AdminPassword is not configured.");

        var admin = new ApplicationUser
        {
            UserName = userName,
            FullName = "System Administrator"
        };

        var created = await userManager.CreateAsync(admin, password);
        if (!created.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create the Admin user: " + string.Join("; ", created.Errors.Select(e => e.Description)));
        }

        await userManager.AddToRoleAsync(admin, RoleNames.Admin);
        return admin;
    }

    private static async Task SeedAllowedTransitionsAsync(AppDbContext db)
    {
        if (await db.AllowedTransitions.AnyAsync())
        {
            return;
        }

        // Developer's interpretation of Batelco's number lifecycle diagram (from status id, to status id).
        (int From, int To)[] transitions =
        [
            (1, 11), (1, 12),                  // NEW -> SENT_TO_PAIR, RELEASED
            (12, 13), (12, 15),                // RELEASED -> RESERVED, WORK_IN_PROGRESS
            (13, 15),                          // RESERVED -> WORK_IN_PROGRESS
            (15, 2), (15, 4),                  // WORK_IN_PROGRESS -> ASSIGNED, UNASSIGNED
            (4, 15),                           // UNASSIGNED -> WORK_IN_PROGRESS
            (5, 2),                            // PORT_IN_NEW -> ASSIGNED
            (2, 3), (2, 10),                   // ASSIGNED -> QUARANTINED, PORT_OUT
            (10, 9),                           // PORT_OUT -> QUARANTINED_PORT_OUT
            (3, 2), (3, 14), (3, 4), (3, 17),  // QUARANTINED -> ASSIGNED, RANDOM, UNASSIGNED, PORT_IN_TERMINATE
            (9, 14), (9, 4),                   // QUARANTINED_PORT_OUT -> RANDOM, UNASSIGNED
            (14, 4)                            // RANDOM -> UNASSIGNED
        ];

        db.AllowedTransitions.AddRange(transitions.Select(t => new AllowedTransition
        {
            FromStatusId = t.From,
            ToStatusId = t.To
        }));

        await db.SaveChangesAsync();
    }

    private static async Task SeedRulesAsync(AppDbContext db, string adminId)
    {
        if (await db.Rules.AnyAsync())
        {
            return;
        }

        db.Rules.AddRange(
            CreateRule(adminId, "INVALID_TRANSITION", "Invalid status transition",
                RuleType.InvalidTransition, Severity.Medium,
                "A number moved between two statuses that the lifecycle does not allow.",
                """{ "excludedStatusIds": [6, 7, 8, 16] }"""),

            CreateRule(adminId, "QUARANTINE_EARLY_EXIT", "Early exit from quarantine",
                RuleType.QuarantineDuration, Severity.High,
                "A number left quarantine before the minimum period for a BTC mobile, BTC fixed-line or non-BTC number.",
                """{ "mobileDays": 90, "fixedLineDays": 180, "nonBtcDays": 30 }"""),

            CreateRule(adminId, "RANDOM_MAX_DAYS", "Too long in RANDOM",
                RuleType.MaxDaysInStatus, Severity.Low,
                "A number stayed in RANDOM longer than allowed before moving to UNASSIGNED.",
                """{ "statusId": 14, "maxDays": 20, "expectedNextStatusId": 4 }"""),

            // Mappings are checked in order and the first match wins. "Rest" means any pool not in knownPools.
            // A mapping without vanityCategories matches any vanity category, including non-vanity numbers.
            CreateRule(adminId, "POST_QUARANTINE_STATE", "Wrong state after quarantine",
                RuleType.PostQuarantineTransition, Severity.Low,
                "After quarantine, a number moved to a state that does not match its pool and service type.",
                """
                {
                  "knownPools": ["Web", "Consumer", "Admin"],
                  "mappings": [
                    { "pool": "Web",      "numberTypeIds": [0, 1], "expectedStatusId": 14, "expectedPoolType": "Admin" },
                    { "pool": "Web",      "numberTypeIds": [2],    "expectedStatusId": 14, "expectedPoolType": "Consumer" },
                    { "pool": "Consumer", "numberTypeIds": [0, 2], "expectedStatusId": 14 },
                    { "pool": "Rest", "numberTypeIds": [1], "vanityCategories": [1, 2, 3, 4, 5],
                      "expectedStatusId": 4, "expectedNumberTypeId": 0, "expectedPoolType": "Admin" },
                    { "pool": "Rest", "numberTypeIds": [1], "vanityCategories": [6],
                      "expectedStatusId": 4, "expectedNumberTypeId": 0, "expectedPoolType": "Consumer" },
                    { "pool": "Rest", "numberTypeIds": [1], "expectedStatusId": 4 },
                    { "pool": "Rest", "numberTypeIds": [2], "expectedStatusId": 4, "expectedNumberTypeId": 0 }
                  ]
                }
                """),

            CreateRule(adminId, "QUARANTINE_OWNER_MISMATCH", "Quarantined number assigned to another customer",
                RuleType.QuarantineReassignOwner, Severity.High,
                "A quarantined number went straight to ASSIGNED for a different customer than before quarantine.",
                """{}""")
        );

        await db.SaveChangesAsync();
    }

    private static Rule CreateRule(string adminId, string code, string name, RuleType type,
        Severity severity, string description, string configurationJson) =>
        new()
        {
            RuleCode = code,
            Name = name,
            RuleType = type,
            Description = description,
            CreatedByUserId = adminId,
            Versions =
            {
                new RuleVersion
                {
                    VersionNumber = 1,
                    ConfigurationJson = configurationJson,
                    Severity = severity,
                    ChangeReason = "Initial version",
                    CreatedByUserId = adminId
                }
            }
        };
}