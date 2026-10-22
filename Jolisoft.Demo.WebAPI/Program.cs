using Jolisoft.Demo.EFLayer.Data.Generated;
using Jolisoft.Demo.WebAPI.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddCors(options => options.AddPolicy("ShowcaseShell", policy =>
	policy.WithOrigins("http://localhost:6173", "http://127.0.0.1:6173")
		.AllowAnyHeader()
		.AllowAnyMethod()));
builder.Services.AddSingleton<IPlatformGateway, FakePlatformGateway>();
builder.Services.AddSingleton<LocalHttpDiagnostics>();
builder.Services.AddSingleton<XmlSerializationWorkbench>();
builder.Services.AddSingleton<ClaimProfileNormalizer>();
builder.Services.AddSingleton<IOrganisationDirectory, FixtureOrganisationDirectory>();
builder.Services.AddSingleton<ClaimProfileResolver>();
builder.Services.AddAuthorization(FixturePolicy.Configure);
builder.Services.AddTransient<FixturePolicyDemo>();
builder.Services.AddSingleton<IObjectStorage>(_ => new FileSystemObjectStorage(
    builder.Configuration["LocalObjectStorage:RootPath"] ?? Path.Combine(builder.Environment.ContentRootPath, ".local-data", "objects")));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
	builder.Services.AddSingleton<IWorkflowStore, InMemoryWorkflowStore>();
}
else
{
	builder.Services.AddDbContext<JolisoftDemoDbContext>(options => options.UseSqlServer(connectionString));
	builder.Services.AddScoped<IWorkflowStore, EfWorkflowStore>();
}

var app = builder.Build();

app.UseMiddleware<RequestTimingMiddleware>();
app.UseMiddleware<HttpDiagnosticsMiddleware>();
app.UseCors("ShowcaseShell");
app.MapControllers();

if (!string.IsNullOrWhiteSpace(connectionString))
{
	using var scope = app.Services.CreateScope();
	scope.ServiceProvider.GetRequiredService<JolisoftDemoDbContext>();
}

app.Run();
