using backend.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<ForumDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("ForumConnectionString")));

var app = builder.Build();

// This thing uses the /Data/DatabaseSeeder.cs class in order to fill the database with test data.
using (var scope = app.Services.CreateScope()){
    var db = scope.ServiceProvider.GetRequiredService<ForumDbContext>();
    db.Database.Migrate();
    if (app.Environment.IsDevelopment())
        await DatabaseSeeder.SeedAsync(db);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
