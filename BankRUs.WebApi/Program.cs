using BankRUs.Application.Authentication;
using BankRUs.Application.Identity;
using BankRUs.Application.Repositories;
using BankRUs.Application.Services;
using BankRUs.Application.UseCases.AddBalance;
using BankRUs.Application.UseCases.DeleteCustomer;
using BankRUs.Application.UseCases.GetCustomers;
using BankRUs.Application.UseCases.GetMyDetails;
using BankRUs.Application.UseCases.GetTransactions;
using BankRUs.Application.UseCases.OpenAccount;
using BankRUs.Application.UseCases.OpenBankAccount;
using BankRUs.Application.UseCases.UpdateAccount;
using BankRUs.Application.UseCases.WithdrawBalance;
using BankRUs.Infrastructure.Authentication;
using BankRUs.Infrastructure.Identity;
using BankRUs.Infrastructure.Persistance;
using BankRUs.Infrastructure.Repositories;
using BankRUs.Infrastructure.Services;
using BankRUs.WebApi.Middlewares;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// TODO add security to US 5, 6, 7

// Add services to the container.
// Handlers
builder.Services.AddScoped<OpenAccountHandler>();
builder.Services.AddScoped<AuthenticateUserHandler>();
builder.Services.AddScoped<OpenBankAccountHandler>();
builder.Services.AddScoped<AddBalanceHandler>();
builder.Services.AddScoped<WithdrawBalanceHandler>();
builder.Services.AddScoped<GetTransactionsHandler>();
builder.Services.AddScoped<GetCustomersHandler>();
builder.Services.AddScoped<UpdateAccountHandler>();
builder.Services.AddScoped<DeleteCustomerHandler>();
builder.Services.AddScoped<GetMyDetailsHandler>();

// Repositories
builder.Services.AddScoped<IBankAccountRepository, BankAccountRepository>();
builder.Services.AddScoped<ITransactionRepository, TransactionRepository>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();

// Services
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IIdentityService, IdentityService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<ITransactionService, TransactionService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IBankAccountService, BankAccountService>();
if (builder.Environment.IsDevelopment()) {
    builder.Services.AddScoped<IEmailSender, FakeEmailSender>();

    builder.Services.AddOpenApi(options =>
    {
        options.AddDocumentTransformer((document, context, cancellationToken) =>
        {
            document.Info.Title = "Bank-R-Us Api";
            document.Info.Description = "Public Bank-R-Us Api";
            document.Info.Version = "v1";
            return Task.CompletedTask;
        });
    });
    builder.Services.AddEndpointsApiExplorer();    
} else {
    builder.Services.AddScoped<IEmailSender, EmailSender>();
}

// Settings from appsettings.json
builder.Services.Configure<PaginationOptions>(builder.Configuration.GetSection(PaginationOptions.SectionName));
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));

// Misc
builder.Services.AddScoped<IAccountNumberGenerator, AccountNumberGenerator>();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
});

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.
    AddControllers()
    .AddNewtonsoftJson();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var jwt = builder.Configuration
        .GetSection(JwtOptions.SectionName)
        .Get<JwtOptions>()!;

    // false endast i dev
    options.RequireHttpsMetadata = builder.Environment.IsProduction();
    options.SaveToken = true;

    options.TokenValidationParameters = new() {
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,

        ValidateAudience = true,
        ValidAudience = jwt.Audience,

        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),

        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),

        NameClaimType = JwtRegisteredClaimNames.Name,
        RoleClaimType = ClaimTypes.Role
    };
});
builder.Services.AddAuthorization();

builder.Host.UseSerilog((hostContext, services, configuration) =>
{
    const string outputTemplate = "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj} {NewLine}{Exception}";
    configuration
        .ReadFrom.Configuration(builder.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File("logs/log-.txt", outputTemplate: outputTemplate, rollingInterval: RollingInterval.Day);
});

WebApplication app = builder.Build();
var loggerConfiguration = new LoggerConfiguration();

if (app.Environment.IsDevelopment()) {
    // Throws an error when running in docker
    try {
        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.Migrate();

        await new IdentitySeeder().SeedAsync(scope.ServiceProvider);
    } catch (Exception) { }

    app.MapOpenApi();
    app.MapScalarApiReference();
}
app.UseRequestTimer();

app.UseHttpsRedirection();

// This order matters Authen before author
app.UseAuthentication();
app.UseAuthorization();


app.MapControllers();

app.MapGet("/", () => Results.Ok("The API is running"));

app.Run();