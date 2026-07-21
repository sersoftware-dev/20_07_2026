using Microsoft.EntityFrameworkCore;
using EyemekpazariCore.Models;
using EyemekpazariCore.Services;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// --- DB CONTEXT EKLEME BÖLÜMÜ ---
// "DefaultConnection" ismi appsettings.json dosyasındaki isimle aynı olmalı
builder.Services.AddDbContext<EyemekpazariContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
// --------------------------------

// Add services to the container.
builder.Services.AddHttpClient();
builder.Services.AddHttpClient<ISmsService, NetgsmSmsHelper>();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddControllersWithViews().AddJsonOptions(options =>
{
    // Döngüsel referansları yok sayarak JSON serileştirme hatalarını önler.
    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// --- Otomatik Veritabanı Sütun Kontrolü ve Güncellemesi ---
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<EyemekpazariContext>();
        db.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'LikesCount' AND Object_ID = Object_ID(N'Restaurants2'))
            BEGIN
                ALTER TABLE Restaurants2 ADD LikesCount INT NOT NULL DEFAULT 0;
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'Rating' AND Object_ID = Object_ID(N'Restaurants2'))
            BEGIN
                ALTER TABLE Restaurants2 ADD Rating FLOAT NOT NULL DEFAULT 4.0;
            END
            IF OBJECT_ID(N'CustomerFavorites') IS NULL
            BEGIN
                CREATE TABLE CustomerFavorites (
                    Id INT IDENTITY(1,1) PRIMARY KEY,
                    CustomerId INT NOT NULL,
                    RestaurantId INT NOT NULL
                );
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'Email' AND Object_ID = Object_ID(N'Customers'))
            BEGIN
                ALTER TABLE Customers ADD Email NVARCHAR(150) NULL;
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'Birthdate' AND Object_ID = Object_ID(N'Customers'))
            BEGIN
                ALTER TABLE Customers ADD Birthdate DATETIME NULL;
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'Password' AND Object_ID = Object_ID(N'Customers'))
            BEGIN
                ALTER TABLE Customers ADD Password NVARCHAR(100) NULL;
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'CampaignEmailOptIn' AND Object_ID = Object_ID(N'Customers'))
            BEGIN
                ALTER TABLE Customers ADD CampaignEmailOptIn BIT NOT NULL DEFAULT 0;
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'CampaignSmsOptIn' AND Object_ID = Object_ID(N'Customers'))
            BEGIN
                ALTER TABLE Customers ADD CampaignSmsOptIn BIT NOT NULL DEFAULT 0;
            END
        ");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Veritabanı sütun kontrolü sırasında hata oluştu: {ex.Message}");
    }
}

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();