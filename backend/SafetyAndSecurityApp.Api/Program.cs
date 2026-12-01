using Microsoft.EntityFrameworkCore;
using SafetyAndSecurityApp.Api.Data;
using SafetyAndSecurityApp.Api.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Add services to the container.
builder.Services.AddOpenApi();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "TMS.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.Cookie.SecurePolicy =
            builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;

        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = 401;
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = 403;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

var app = builder.Build();
app.UseCors("AllowReactFrontend");

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    await DbSeeder.SeedAsync(db);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

// Authenticate a user
app.MapPost("/api/auth/login", async (
    LoginRequest request,
    AppDbContext db,
    IPasswordHasher<User> passwordHasher,
    HttpContext context) =>
{
    if (string.IsNullOrWhiteSpace(request.Username) ||
        string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new
        {
            message = "Username and password are required."
        });
    }

    var normalizedUsername =
        request.Username.Trim().ToLowerInvariant();

    var user = await db.Users
        .FirstOrDefaultAsync(u =>
            u.Username == normalizedUsername);

    if (user == null)
    {
        return Results.Unauthorized();
    }

    var passwordResult = passwordHasher.VerifyHashedPassword(
        user,
        user.PasswordHash,
        request.Password
    );

    if (passwordResult == PasswordVerificationResult.Failed)
    {
        return Results.Unauthorized();
    }

    // Ensure the account has a recognized role.
    if (user.Role is not ("developer" or "admin" or "officer" or "sells"))
    {
        return Results.Unauthorized();
    }

    // Create the authenticated user's identity.
    var claims = new List<Claim>
    {
        new Claim(
            ClaimTypes.NameIdentifier,
            user.Id.ToString()
        ),
        new Claim(
            ClaimTypes.Name,
            user.Username
        ),
        new Claim(
            ClaimTypes.Role,
            user.Role
        ),
        new Claim(
            "FullName",
            user.FullName
        )
    };

    var identity = new ClaimsIdentity(
        claims,
        CookieAuthenticationDefaults.AuthenticationScheme
    );

    var principal = new ClaimsPrincipal(identity);

    // Create the authentication cookie.
    await context.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        principal
    );

    return Results.Ok(new
    {
        id = user.Id,
        username = user.Username,
        role = user.Role,
        fullName = user.FullName
    });
}).AllowAnonymous();

// Retrieve the currently authenticated user
app.MapGet("/api/auth/me", (HttpContext context) =>
{
    var user = context.User;

    return Results.Ok(new
    {
        id = int.Parse(
            user.FindFirstValue(ClaimTypes.NameIdentifier)!
        ),
        username = user.Identity?.Name,
        role = user.FindFirstValue(ClaimTypes.Role),
        fullName = user.FindFirstValue("FullName")
    });
}).RequireAuthorization();

// End the authenticated user's session
app.MapPost("/api/auth/logout", async (HttpContext context) =>
{
    await context.SignOutAsync(
        CookieAuthenticationDefaults.AuthenticationScheme
    );

    return Results.Ok(new
    {
        message = "Successfully logged out."
    });
}).RequireAuthorization();

// Temporary endpoint for testing role authorization
app.MapGet("/api/auth/check", () =>
{
    return Results.Ok(new
    {
        message = "Developer access granted."
    });
}).RequireAuthorization(policy =>
    policy.RequireRole("developer"));

app.MapGet("/api/vehicles/search", async (
    string plate,
    AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(plate))
    {
        return Results.BadRequest(new
        {
            message = "License plate is required."
        });
    }

    var normalizedPlate = plate.Trim().ToUpperInvariant();

    var vehicles = await db.Vehicles
        .Where(v => v.LicensePlate == normalizedPlate)
        .ToListAsync();

    return Results.Ok(vehicles);
});

app.MapGet("/api/violationtypes", async (AppDbContext db) =>
{
    var violationTypes = await db.ViolationTypes
        .OrderBy(v => v.Name)
        .ToListAsync();

    return Results.Ok(violationTypes);
});

app.MapGet("/api/parkingviolations", async (AppDbContext db) =>
{
    var violations = await db.ParkingViolations
        .OrderByDescending(v => v.DateIssued)
        .ToListAsync();

    return Results.Ok(violations);
});


app.MapPost("/api/parkingviolations", async (
    ParkingViolation violation,
    AppDbContext db) =>
{
    // Require an original ticket creator.
    if (string.IsNullOrWhiteSpace(violation.CreatedById))
    {
        return Results.BadRequest(new
        {
            message = "Ticket creator is required."
        });
    }

    // Make sure the ticket has a valid status.
    if (violation.Status != "draft" &&
        violation.Status != "issued")
    {
        return Results.BadRequest(new
        {
            message = "Invalid ticket status."
        });
    }

    // Only require completed information when issuing a ticket.
    // Drafts can be saved with missing information.
    if (violation.Status == "issued")
    {
        if (string.IsNullOrWhiteSpace(violation.LicensePlate))
            return Results.BadRequest(new
            {
                message = "License plate is required."
            });

        if (string.IsNullOrWhiteSpace(violation.State))
            return Results.BadRequest(new
            {
                message = "License plate state is required."
            });

        if (string.IsNullOrWhiteSpace(violation.ViolationType))
            return Results.BadRequest(new
            {
                message = "Violation type is required."
            });

        if (string.IsNullOrWhiteSpace(violation.Location))
            return Results.BadRequest(new
            {
                message = "Location is required."
            });
    }

    // Fine amounts cannot be negative, even for drafts.
    if (violation.FineAmount < 0)
        return Results.BadRequest(new
        {
            message = "Fine amount cannot be negative."
        });

    // Look up all selected violation types.
    var selectedNames = violation.ViolationType
        .Split(';', StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)
        .Distinct()
        .ToList();

    // Issued tickets must contain at least one violation.
    if (violation.Status == "issued" && selectedNames.Count == 0){
    return Results.BadRequest(new
    {
        message = "Violation type is required."
    });
    }

    if (selectedNames.Count > 0)
    {
        var selectedTypes = await db.ViolationTypes
            .Where(v => selectedNames.Contains(v.Name))
            .ToListAsync();

        if (selectedTypes.Count != selectedNames.Count)
        {
            var invalidNames = selectedNames
                .Except(selectedTypes.Select(v => v.Name))
                .ToList();

            Console.WriteLine(
                $"Received violations: {string.Join(" | ", selectedNames)}"
            );

            Console.WriteLine(
                $"Matched violations: {string.Join(" | ", selectedTypes.Select(v => v.Name))}"
            );

            return Results.BadRequest(new
            {
                message = $"Invalid violation types: {string.Join(", ", invalidNames)}"
            });
        }

        // Calculate the combined fine.
        violation.FineAmount = selectedTypes
            .Sum(v => v.DefaultFine);

        // Preserve the ID relationship for single violations.
        violation.ViolationTypeId =
            selectedTypes.Count == 1
                ? selectedTypes[0].Id
                : null;

        // Store all selected violation names.
        violation.ViolationType =
            string.Join("; ", selectedNames);
    }
    else
    {
        // Drafts may not have violations selected yet.
        violation.ViolationTypeId = null;
        violation.ViolationType = string.Empty;
        violation.FineAmount = 0;
    }


    // Assign the database ID and timestamp.
    violation.Id = 0;
    violation.DateIssued = DateTime.UtcNow;
    violation.AppealRequestedAt = null;
    violation.AppealDecision = null;
    violation.AppealDecidedAt = null;

    // Save the ticket to SQLite.
    db.ParkingViolations.Add(violation);
    await db.SaveChangesAsync();

    return Results.Created(
        $"/api/parkingviolations/{violation.Id}",
        violation
    );
});


app.MapPut("/api/parkingviolations/{id:int}", async (
    int id,
    ParkingViolation updatedViolation,
    AppDbContext db) =>
{
    // Find the existing ticket in SQLite.
    var existingViolation = await db.ParkingViolations
        .FindAsync(id);

    if (existingViolation == null)
    {
        return Results.NotFound(new
        {
            message = "Ticket not found."
        });
    }

// Determine the current and requested ticket statuses.
var currentStatus = existingViolation.Status;
var requestedStatus = updatedViolation.Status;

// Console.WriteLine($"Ticket ID: {id}");
// Console.WriteLine($"Current status: {currentStatus}");
// Console.WriteLine($"Requested status: {requestedStatus}");
// Console.WriteLine($"Received appeal date: {updatedViolation.AppealRequestedAt}");

// Validate the requested workflow transition.
var validTransition = currentStatus switch
{
    "draft" => requestedStatus is "draft" or "issued",

    "issued" => requestedStatus is "issued" or "reviewed"
        or "flagged" or "appealed",

    "reviewed" => requestedStatus is "reviewed" or "submitted"
        or "flagged" or "appealed",

    "flagged" => requestedStatus is "flagged" or "issued",

    "appealed" => requestedStatus is "appealed" or "issued" 
        or "reviewed" or "resolved",
    
    "submitted" => requestedStatus == "resolved",

    "resolved" => false,

    _ => false
};

if (!validTransition)
{
    return Results.BadRequest(new
    {
        message = $"Cannot change ticket status from {currentStatus} to {requestedStatus}."
    });
}

// Submitted tickets are locked and can only be resolved.
if (currentStatus == "submitted" &&
    requestedStatus == "resolved")
{
    existingViolation.Status = "resolved";

    await db.SaveChangesAsync();

    return Results.Ok(existingViolation);
}

// Prevent submission before the appeal and grace periods expire.
if (currentStatus == "reviewed" &&
    requestedStatus == "submitted")
{
    var submissionDeadline =
        existingViolation.DateIssued.AddDays(17);

    if (DateTime.UtcNow < submissionDeadline)
    {
        return Results.BadRequest(new
        {
            message = "This ticket cannot be submitted until the 10-day appeal period and 7-day grace period have expired.",
            submissionDeadline = submissionDeadline
        });
    }
}

// Validate new appeal requests.
if (requestedStatus == "appealed" &&
    currentStatus != "appealed")
{
    // Prevent a second appeal after a decision has been made.
    if (!string.IsNullOrWhiteSpace(existingViolation.AppealDecision))
    {
        return Results.BadRequest(new
        {
            message = "An appeal decision has already been made for this ticket."
        });
    }

    var appealDeadline =
        existingViolation.DateIssued.AddDays(10);

    var graceDeadline =
        existingViolation.DateIssued.AddDays(17);

    var now = DateTime.UtcNow;

    // Appeals must be entered before the grace period expires.
    if (now >= graceDeadline)
    {
        return Results.BadRequest(new
        {
            message = "The 7-day appeal entry grace period has expired.",
            graceDeadline = graceDeadline
        });
    }

    // Require the date the student requested the appeal.
    if (!updatedViolation.AppealRequestedAt.HasValue)
    {
        return Results.BadRequest(new
        {
            message = "The appeal request date is required."
        });
    }

    var appealRequestedAt =
        updatedViolation.AppealRequestedAt.Value;

    // Require an explicitly UTC timestamp.
    if (appealRequestedAt.Kind != DateTimeKind.Utc)
    {
        return Results.BadRequest(new
        {
            message = "The appeal request date must be provided in UTC."
        });
    }

    // An appeal cannot occur before the ticket was issued.
    if (appealRequestedAt < existingViolation.DateIssued)
    {
        return Results.BadRequest(new
        {
            message = "The appeal request date cannot be before the ticket issuance date."
        });
    }

    // An appeal cannot be requested in the future.
    if (appealRequestedAt > now)
    {
        return Results.BadRequest(new
        {
            message = "The appeal request date cannot be in the future."
        });
    }

    // The student must have requested the appeal within 10 days.
    if (appealRequestedAt >= appealDeadline)
    {
        return Results.BadRequest(new
        {
            message = "The student must request the appeal within 10 days of the ticket being issued.",
            appealDeadline = appealDeadline
        });
    }

    // Record when the student requested the appeal.
    existingViolation.AppealRequestedAt = appealRequestedAt;
    // Console.WriteLine($"Assigned appeal date: {existingViolation.AppealRequestedAt}");
}

    // Require complete information unless the ticket remains a draft.
if (requestedStatus != "draft")    
    {
        if (string.IsNullOrWhiteSpace(updatedViolation.LicensePlate))
            return Results.BadRequest(new
            {
                message = "License plate is required."
            });

        if (string.IsNullOrWhiteSpace(updatedViolation.State))
            return Results.BadRequest(new
            {
                message = "License plate state is required."
            });

        if (string.IsNullOrWhiteSpace(updatedViolation.ViolationType))
            return Results.BadRequest(new
            {
                message = "Violation type is required."
            });

        if (string.IsNullOrWhiteSpace(updatedViolation.Location))
            return Results.BadRequest(new
            {
                message = "Location is required."
            });
    }

    if (updatedViolation.FineAmount < 0)
    {
        return Results.BadRequest(new
        {
            message = "Fine amount cannot be negative."
        });
    }

    // Determine whether an appeal is being approved.
    var isApprovingAppeal =
        currentStatus == "appealed" &&
        (requestedStatus == "reviewed" ||
        requestedStatus == "resolved");

    // Validate the adjusted fine for approved appeals.
    if (isApprovingAppeal)
    {
        if (updatedViolation.FineAmount > existingViolation.FineAmount)
        {
            return Results.BadRequest(new
            {
                message = "The adjusted fine cannot exceed the original fine."
            });
        }

        if (decimal.Round(updatedViolation.FineAmount, 2)
            != updatedViolation.FineAmount)
        {
            return Results.BadRequest(new
            {
                message = "The adjusted fine cannot contain more than two decimal places."
            });
        }

        if (requestedStatus == "resolved" &&
            updatedViolation.FineAmount != 0)
        {
            return Results.BadRequest(new
            {
                message = "An approved appeal can only be resolved if the remaining fine is zero."
            });
        }

        if (requestedStatus == "reviewed" &&
            updatedViolation.FineAmount <= 0)
        {
            return Results.BadRequest(new
            {
                message = "A partially approved appeal must have a remaining fine greater than zero."
            });
        }
    }

    // Look up the selected violation type.
    var selectedNames = updatedViolation.ViolationType
        .Split(';', StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)
        .Distinct()
        .ToList();

    // Non-draft tickets must contain at least one valid violation.
    if (requestedStatus != "draft" && selectedNames.Count == 0)
    {
        return Results.BadRequest(new
        {
            message = "Violation type is required."
        });
    }

    if (selectedNames.Count > 0)
    {
        var selectedTypes = await db.ViolationTypes
            .Where(v => selectedNames.Contains(v.Name))
            .ToListAsync();

        if (selectedTypes.Count != selectedNames.Count)
        {
            var invalidNames = selectedNames
                .Except(selectedTypes.Select(v => v.Name))
                .ToList();

            Console.WriteLine(
                $"Received violations: {string.Join(" | ", selectedNames)}"
            );

            Console.WriteLine(
                $"Matched violations: {string.Join(" | ", selectedTypes.Select(v => v.Name))}"
            );

            return Results.BadRequest(new
            {
                message = $"Invalid violation types: {string.Join(", ", invalidNames)}"
            });
        }

        // Preserve the fine for workflow transitions and
        // tickets that have already received an appeal decision.
        if (isApprovingAppeal)
        {
            // Keep the adjusted fine supplied by the administrator.
        }
        else if (
            currentStatus != requestedStatus &&
            !(currentStatus == "draft" && requestedStatus == "issued") &&
            !(currentStatus == "flagged" && requestedStatus == "issued")
        )
        {
            updatedViolation.FineAmount = existingViolation.FineAmount;
        }
        else if (existingViolation.AppealDecision == "approved")
        {
            updatedViolation.FineAmount = existingViolation.FineAmount;
        }
        else
        {
            // Calculate the combined fine for normal ticket edits.
            updatedViolation.FineAmount = selectedTypes
                .Sum(v => v.DefaultFine);
        }

        // Preserve the existing ID relationship for single violations.
        existingViolation.ViolationTypeId =
            selectedTypes.Count == 1
                ? selectedTypes[0].Id
                : null;

        updatedViolation.ViolationType =
            string.Join("; ", selectedNames);
    }
    else
    {
        existingViolation.ViolationTypeId = null;
        updatedViolation.FineAmount = 0;
    }

    // Update the ticket's editable fields.
    existingViolation.StudentId = updatedViolation.StudentId;
    existingViolation.ViolatorName = updatedViolation.ViolatorName;
    existingViolation.LicensePlate = updatedViolation.LicensePlate;
    existingViolation.State = updatedViolation.State;
    existingViolation.ParkingPassId = updatedViolation.ParkingPassId;
    existingViolation.VehicleMake = updatedViolation.VehicleMake;
    existingViolation.VehicleModel = updatedViolation.VehicleModel;
    existingViolation.VehicleColor = updatedViolation.VehicleColor;
    existingViolation.ViolationType = updatedViolation.ViolationType;
    existingViolation.Location = updatedViolation.Location;
    existingViolation.FineAmount = updatedViolation.FineAmount;
    existingViolation.Notes = updatedViolation.Notes;

    // Set the actual issuance date when issuing a draft.
    if (currentStatus == "draft" && requestedStatus == "issued")
    {
        existingViolation.DateIssued = DateTime.UtcNow;
    }

    // Record the administrator's appeal decision.
    if (currentStatus == "appealed")
    {
        if (isApprovingAppeal)
        {
            existingViolation.AppealDecision = "approved";
            existingViolation.AppealDecidedAt = DateTime.UtcNow;
        }
        else if (requestedStatus == "issued")
        {
            existingViolation.AppealDecision = "denied";
            existingViolation.AppealDecidedAt = DateTime.UtcNow;
        }
    }

    // Update the ticket status.
    existingViolation.Status = requestedStatus;

    // Preserve the original ticket ID, officer, and creator.
    await db.SaveChangesAsync();

    return Results.Ok(existingViolation);
});


app.Run();

record LoginRequest(string Username, string Password);
