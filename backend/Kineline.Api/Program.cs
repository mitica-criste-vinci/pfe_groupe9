var builder = WebApplication.CreateBuilder(args);

const string AngularDev = "AngularDev";
builder.Services.AddCors(options =>
{
    options.AddPolicy(AngularDev, policy => policy
        .WithOrigins("http://localhost:4200")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();
app.UseCors(AngularDev);

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    message = "L’API Kineline répond.",
    database = "non configurée"
}));

app.MapGet("/api/courses", () => Results.Ok(new[]
{
    new Course(1, "Aquabike", "Lundi", "18:30", 12, 8),
    new Course(2, "Aquagym", "Mardi", "09:45", 10, 4),
    new Course(3, "Aquapower", "Jeudi", "18:30", 12, 6)
}));

app.Run();

record Course(int Id, string Activity, string Day, string StartTime, int Capacity, int Reserved);
