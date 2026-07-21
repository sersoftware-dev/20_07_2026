#nullable enable
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using EyemekpazariCore.Models;
using Microsoft.EntityFrameworkCore;
using EyemekpazariCore.Services;

namespace EyemekpazariCore.Controllers;

public class HomeController : Controller
{
    private readonly EyemekpazariContext _db;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ISmsService _smsService;

    public HomeController(EyemekpazariContext db, IConfiguration configuration, IHttpClientFactory httpClientFactory,
        ISmsService smsService)
    {
        _db = db;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _smsService = smsService;
    }

    [HttpGet]
    public async Task<JsonResult> GetProvinces()
    {
        var provinces = await _db.provinces.OrderBy(p => p.name).ToListAsync();
        return Json(provinces);
    }

    [HttpGet]
    public async Task<JsonResult> GetDistricts(int provinceId)
    {
        var districts = await _db.district
            .Where(d => d.province_id == provinceId)
            .OrderBy(d => d.name)
            .ToListAsync();
        return Json(districts);
    }

    [HttpGet]
    public async Task<JsonResult> GetNeighborhoods(int districtId)
    {
        var neighborhoods = await _db.neighborhoods
            .Where(n => n.district_id == districtId)
            .OrderBy(n => n.name)
            .ToListAsync();
        return Json(neighborhoods);
    }

    [HttpGet]
    public async Task<JsonResult> ReverseGeocodeGoogle(double lat, double lon)
    {
        var apiKey = _configuration["GoogleMaps:ApiKey"];
        if (string.IsNullOrEmpty(apiKey))
        {
            return Json(new { success = false, message = "Google API anahtarı yapılandırılmamış." });
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            // Kısıtlamaları aşmak için Referer ekle
            client.DefaultRequestHeaders.Add("Referer", "https://test.e-yemekpazari.com/");

            var requestUrl =
                $"https://maps.googleapis.com/maps/api/geocode/json?latlng={lat.ToString(CultureInfo.InvariantCulture)},{lon.ToString(CultureInfo.InvariantCulture)}&language=tr&key={apiKey}";
            var responseMessage = await client.GetAsync(requestUrl);
            var responseContent = await responseMessage.Content.ReadAsStringAsync();

            // ... (rest of the code remains same)

            if (!responseMessage.IsSuccessStatusCode)
            {
                return Json(new
                {
                    success = false, message = "Google Geocoding API isteği başarısız.",
                    status = responseMessage.StatusCode.ToString(), detail = responseContent
                });
            }

            var response = System.Text.Json.JsonSerializer.Deserialize<GoogleGeocodeResponse>(responseContent);
            if (response == null)
            {
                return Json(new { success = false, message = "Google Geocoding API yanıtı boş." });
            }

            if (response.Status != "OK")
            {
                return Json(new
                {
                    success = false,
                    message = response.ErrorMessage ?? response.Status ?? "Google Geocoding başarısız.",
                    status = response.Status, detail = responseContent
                });
            }

            var result = response.Results?.FirstOrDefault();
            if (result == null)
            {
                return Json(new
                {
                    success = false, message = "Adres bulunamadı.", status = response.Status, detail = responseContent
                });
            }

            return Json(new
            {
                success = true,
                formattedAddress = result.FormattedAddress,
                detailedAddress = BuildDetailedAddress(result),
                neighborhood = GetAddressComponent(result, "administrative_area_level_4") ??
                               GetAddressComponent(result, "neighborhood") ??
                               GetAddressComponent(result, "sublocality_level_1") ?? "",
                district = GetAddressComponent(result, "administrative_area_level_2") ?? GetAddressComponent(result, "locality") ?? "",
                province = GetAddressComponent(result, "administrative_area_level_1") ?? "",
                street = GetAddressComponent(result, "route"),
                avenue = GetAddressComponent(result, "intersection"),
                streetNumber = GetAddressComponent(result, "street_number"),
                lat = result.Geometry?.Location?.Lat ?? 0,
                lon = result.Geometry?.Location?.Lng ?? 0
            });
        }
        catch (Exception ex)
        {
            return Json(new
                { success = false, message = "Google Geocoding isteği sırasında hata oluştu.", detail = ex.Message });
        }
    }

    [HttpGet]
    public async Task<JsonResult> CheckServiceArea(int restaurantId, string neighborhoodName, string districtName,
        string provinceName)
    {
        if (string.IsNullOrEmpty(neighborhoodName))
        {
            return Json(new { success = false, message = "Mahalle bilgisi bulunamadı." });
        }

        try
        {
            // Temizlik işlemleri
            var cleanNeighborhood = neighborhoodName.Replace(" Mahallesi", "", StringComparison.OrdinalIgnoreCase)
                .Replace(" Mh.", "", StringComparison.OrdinalIgnoreCase).Trim();
            var cleanDistrict = districtName?.Replace(" İlçesi", "", StringComparison.OrdinalIgnoreCase)
                ?.Replace(" İlçe", "", StringComparison.OrdinalIgnoreCase)?.Trim() ?? "";
            var cleanProvince = provinceName?.Trim() ?? "";

            // 1. İli Bul
            var province = await _db.provinces.FirstOrDefaultAsync(p =>
                p.name != null && (p.name.Contains(cleanProvince) || cleanProvince.Contains(p.name)));
            if (province == null)
            {
                return Json(new { success = false, message = "İl bilgisi sistemde bulunamadı." });
            }

            // 2. İlçeyi Bul (O ile ait olanlar içinden)
            var districts = await _db.district.Where(d => d.province_id == province.id).ToListAsync();
            var district = districts.FirstOrDefault(d =>
                d.name != null && (d.name.Contains(cleanDistrict, StringComparison.OrdinalIgnoreCase) ||
                                   cleanDistrict.Contains(d.name, StringComparison.OrdinalIgnoreCase)));

            if (district == null)
            {
                return Json(new { success = false, message = "İlçe bilgisi sistemde bulunamadı." });
            }

            // 3. Mahalleyi Bul (O ilçeye ait olanlar içinden)
            var neighborhoods = await _db.neighborhoods.Where(n => n.district_id == district.id).ToListAsync();
            var neighborhood = neighborhoods.FirstOrDefault(n => n.name != null && (
                n.name.Equals(cleanNeighborhood, StringComparison.OrdinalIgnoreCase) ||
                n.name.Contains(cleanNeighborhood, StringComparison.OrdinalIgnoreCase) ||
                cleanNeighborhood.Contains(n.name, StringComparison.OrdinalIgnoreCase)
            ));

            if (neighborhood == null)
            {
                return Json(new { success = false, message = "Mahalle bilgisi sistemde bulunamadı." });
            }

            // 4. Restoran bu mahalleye hizmet veriyor mu?
            var serviceArea = await _db.RestaurantNeighborhoods
                .FirstOrDefaultAsync(rn =>
                    rn.RestaurantId == restaurantId && rn.NeighborhoodId == neighborhood.id && rn.IsActive);

            if (serviceArea != null)
            {
                return Json(new
                {
                    success = true,
                    minBasketAmount = serviceArea.MinBasketAmount
                });
            }

            return Json(new
            {
                success = false,
                message =
                    $"Bulunduğunuz konuma ({cleanProvince}/{cleanDistrict}/{cleanNeighborhood}) restoran hizmet vermemektedir."
            });
        }
        catch (Exception ex)
        {
            return Json(new
                { success = false, message = "Hizmet alanı kontrolü sırasında hata oluştu.", detail = ex.Message });
        }
    }

    [HttpGet]
    public async Task<JsonResult> SearchAddressGoogle(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Json(new { success = false });

        var apiKey = _configuration["GoogleMaps:ApiKey"];
        if (string.IsNullOrEmpty(apiKey))
        {
            return Json(new { success = false, message = "Google API anahtarı yapılandırılmamış." });
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            // Kısıtlamaları aşmak için Referer ekle
            client.DefaultRequestHeaders.Add("Referer", "https://test.e-yemekpazari.com/");

            // 1. Google Places Autocomplete API ile önerileri al
            var autocompleteUrl =
                $"https://maps.googleapis.com/maps/api/place/autocomplete/json?input={Uri.EscapeDataString(query)}&components=country:TR&language=tr&key={apiKey}";
            var autocompleteResponse = await client.GetAsync(autocompleteUrl);
            var autocompleteContent = await autocompleteResponse.Content.ReadAsStringAsync();
            var autocompleteResult =
                System.Text.Json.JsonSerializer.Deserialize<GooglePlacesAutocompleteResponse>(autocompleteContent);

            if (autocompleteResult?.Status == "OK" && autocompleteResult.Predictions != null &&
                autocompleteResult.Predictions.Any())
            {
                var searchResults = new List<AddressSearchResult>();

                foreach (var prediction in autocompleteResult.Predictions.Take(5))
                {
                    var detailsUrl =
                        $"https://maps.googleapis.com/maps/api/place/details/json?place_id={prediction.PlaceId}&language=tr&fields=formatted_address,address_components,geometry&key={apiKey}";
                    var detailsResponse = await client.GetAsync(detailsUrl);
                    var detailsContent = await detailsResponse.Content.ReadAsStringAsync();
                    var detailsResult =
                        System.Text.Json.JsonSerializer.Deserialize<GooglePlaceDetailsResponse>(detailsContent);

                    if (detailsResult?.Status == "OK" && detailsResult.Result != null)
                    {
                        var r = detailsResult.Result;
                        var geocodeResult = new GoogleGeocodeResult
                        {
                            FormattedAddress = r.FormattedAddress,
                            AddressComponents = r.AddressComponents,
                            Geometry = r.Geometry
                        };

                        searchResults.Add(new AddressSearchResult
                        {
                            formattedAddress = r.FormattedAddress,
                            detailedAddress = BuildDetailedAddress(geocodeResult),
                            neighborhood = GetAddressComponent(geocodeResult, "administrative_area_level_4") ??
                                           GetAddressComponent(geocodeResult, "neighborhood") ??
                                           GetAddressComponent(geocodeResult, "sublocality_level_1") ?? "",
                            district = GetAddressComponent(geocodeResult, "administrative_area_level_2") ?? GetAddressComponent(geocodeResult, "locality") ?? "",
                            province = GetAddressComponent(geocodeResult, "administrative_area_level_1") ?? "",
                            street = GetAddressComponent(geocodeResult, "route"),
                            avenue = GetAddressComponent(geocodeResult, "intersection"),
                            streetNumber = GetAddressComponent(geocodeResult, "street_number"),
                            lat = r.Geometry?.Location?.Lat ?? 0,
                            lon = r.Geometry?.Location?.Lng ?? 0
                        });
                    }
                }

                if (searchResults.Any())
                {
                    return Json(new { success = true, results = searchResults });
                }
            }
            else if (autocompleteResult != null && autocompleteResult.Status != "OK" &&
                     autocompleteResult.Status != "ZERO_RESULTS")
            {
                // Eğer hata ZERO_RESULTS değilse (yani teknik bir hata ise), hatayı dön
                return Json(new { success = false, message = $"Google Places Hatası: {autocompleteResult.Status}" });
            }

            // Places API sonuç vermezse eski Geocoding API yöntemini fallback olarak kullan
            var geocodeUrl =
                $"https://maps.googleapis.com/maps/api/geocode/json?address={Uri.EscapeDataString(query)}&components=country:TR&language=tr&key={apiKey}";
            var geocodeResponse = await client.GetAsync(geocodeUrl);
            var geocodeContent = await geocodeResponse.Content.ReadAsStringAsync();
            var response = System.Text.Json.JsonSerializer.Deserialize<GoogleGeocodeResponse>(geocodeContent);

            if (response?.Status == "OK" && response.Results != null)
            {
                var results = response.Results.Select(r => new AddressSearchResult
                {
                    formattedAddress = r.FormattedAddress,
                    detailedAddress = BuildDetailedAddress(r),
                    neighborhood = GetAddressComponent(r, "administrative_area_level_4") ??
                                   GetAddressComponent(r, "neighborhood") ??
                                   GetAddressComponent(r, "sublocality_level_1") ?? "",
                    district = GetAddressComponent(r, "administrative_area_level_2") ?? GetAddressComponent(r, "locality") ?? "",
                    province = GetAddressComponent(r, "administrative_area_level_1") ?? "",
                    street = GetAddressComponent(r, "route"),
                    avenue = GetAddressComponent(r, "intersection"),
                    streetNumber = GetAddressComponent(r, "street_number"),
                    lat = r.Geometry?.Location?.Lat ?? 0,
                    lon = r.Geometry?.Location?.Lng ?? 0
                }).ToList();

                return Json(new { success = true, results });
            }

            string finalMessage = response?.Status == "ZERO_RESULTS"
                ? "Sonuç bulunamadı."
                : $"Google Geocode Hatası: {response?.Status}";
            return Json(new { success = false, message = finalMessage });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = "Sistem hatası.", detail = ex.Message });
        }
    }

    private class GooglePlacesAutocompleteResponse
    {
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("predictions")] public List<GooglePrediction>? Predictions { get; set; }
    }

    private class GooglePrediction
    {
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("place_id")] public string? PlaceId { get; set; }
    }

    private class GooglePlaceDetailsResponse
    {
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("result")] public GooglePlaceDetail? Result { get; set; }
    }

    private class GooglePlaceDetail
    {
        [JsonPropertyName("formatted_address")]
        public string? FormattedAddress { get; set; }

        [JsonPropertyName("address_components")]
        public List<GoogleAddressComponent>? AddressComponents { get; set; }

        [JsonPropertyName("geometry")] public GoogleGeometry? Geometry { get; set; }
    }

    public class GoogleAddressComponent
    {
        [JsonPropertyName("long_name")] public string? LongName { get; set; }
        [JsonPropertyName("short_name")] public string? ShortName { get; set; }
        [JsonPropertyName("types")] public List<string>? Types { get; set; }
    }

    public class GoogleGeometry
    {
        [JsonPropertyName("location")] public GoogleLocation? Location { get; set; }
    }

    public class GoogleLocation
    {
        [JsonPropertyName("lat")] public double Lat { get; set; }
        [JsonPropertyName("lng")] public double Lng { get; set; }
    }

    public class GoogleGeocodeResponse
    {
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("error_message")] public string? ErrorMessage { get; set; }
        [JsonPropertyName("results")] public List<GoogleGeocodeResult>? Results { get; set; }
    }

    public class GoogleGeocodeResult
    {
        [JsonPropertyName("formatted_address")]
        public string? FormattedAddress { get; set; }

        [JsonPropertyName("address_components")]
        public List<GoogleAddressComponent>? AddressComponents { get; set; }

        [JsonPropertyName("geometry")] public GoogleGeometry? Geometry { get; set; }
    }

    public class AddressSearchResult
    {
        public string? formattedAddress { get; set; }
        public string? detailedAddress { get; set; }
        public string? neighborhood { get; set; }
        public string? district { get; set; }
        public string? province { get; set; }
        public string? street { get; set; }
        public string? avenue { get; set; }
        public string? streetNumber { get; set; }
        public double lat { get; set; }
        public double lon { get; set; }
    }

    private string? GetAddressComponent(GoogleGeocodeResult result, string type)
    {
        return result?.AddressComponents?.FirstOrDefault(c => c.Types != null && c.Types.Contains(type))?.LongName;
    }

    private string BuildDetailedAddress(GoogleGeocodeResult result)
    {
        if (result == null) return string.Empty;
        var parts = new List<string>();
        var neighborhood = GetAddressComponent(result, "neighborhood") ??
                           GetAddressComponent(result, "administrative_area_level_4");
        if (!string.IsNullOrEmpty(neighborhood)) parts.Add(neighborhood + (neighborhood.ToLower(new System.Globalization.CultureInfo("tr-TR")).Contains("mah") ? "" : " Mah."));
        var route = GetAddressComponent(result, "route");
        if (!string.IsNullOrEmpty(route)) parts.Add(route);
        var streetNumber = GetAddressComponent(result, "street_number");
        if (!string.IsNullOrEmpty(streetNumber)) parts.Add("No: " + streetNumber);
        
        var addr = string.Join(", ", parts);
        
        var district = GetAddressComponent(result, "administrative_area_level_2") ?? GetAddressComponent(result, "locality");
        var province = GetAddressComponent(result, "administrative_area_level_1");
        
        var regionParts = new List<string>();
        if (!string.IsNullOrEmpty(district)) regionParts.Add(district);
        if (!string.IsNullOrEmpty(province)) regionParts.Add(province);
        
        if (regionParts.Any()) addr += (string.IsNullOrEmpty(addr) ? "" : ", ") + string.Join(" / ", regionParts);
        
        return addr;
    }

    public async Task<IActionResult> Index(string? search, string? neighborhood, string? district, string? province)
    {
        // --- BEĞENİ VE GİRİŞ DURUMU YÜKLEME ---
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        ViewBag.IsLoggedIn = customerId.HasValue;
        if (customerId.HasValue)
        {
            ViewBag.FavoriteRestaurantIds = await _db.CustomerFavorites
                .Where(f => f.CustomerId == customerId.Value)
                .Select(f => f.RestaurantId)
                .ToListAsync();
        }
        else
        {
            ViewBag.FavoriteRestaurantIds = new List<int>();
        }
        // --------------------------------------

        var paymentMethods = await _db.paymentMethods.ToListAsync();
        ViewBag.PaymentMethods = paymentMethods;

        var menusQuery = _db.Menus
            .Where(m => m.IsActive && !m.Deleted)
            .Include(m => m.Restaurant)
            .Include(m => m.Prices)
            .AsQueryable();

        // 2. NORMALİZASYON FONKSİYONU (Eşleşme için i/ı farkını ortadan kaldırır)
        string normalize(string? text) => (text ?? "").ToLower(new System.Globalization.CultureInfo("tr-TR"))
            .Replace("ı", "i") // Kritik: Kazımıye/Kazımiye farkını önler
            .Replace(" mahallesi", "").Replace(" mah.", "").Replace(" mh.", "")
            .Replace(" ilçesi", "").Replace(" ilçe", "").Trim();

        // 3. KONUM BAZLI FİLTRELEME
        int? targetNeighborhoodId = null;
        if (!string.IsNullOrEmpty(neighborhood))
        {
            var normNeighborhood = normalize(neighborhood);
            var normDistrict = normalize(district ?? "");

            var allNeighborhoods = await _db.neighborhoods
                .Include(n => n.District)
                .ThenInclude(d => d!.Province)
                .ToListAsync();

            // En doğru mahalleyi bul (Mahalle ismi içermeli VE İlçe ismi içermeli)
            var dbNeighborhood = allNeighborhoods.FirstOrDefault(n =>
                (normalize(n.name).Equals(normNeighborhood) || normalize(n.name).Contains(normNeighborhood) ||
                 normNeighborhood.Contains(normalize(n.name))) &&
                (string.IsNullOrEmpty(normDistrict) || (n.District != null &&
                                                        (normalize(n.District.name).Contains(normDistrict) ||
                                                         normDistrict.Contains(normalize(n.District.name)))))
            );

            if (dbNeighborhood != null)
            {
                targetNeighborhoodId = dbNeighborhood.id;
                ViewBag.SelectedNeighborhoodName = $"{dbNeighborhood.name} / {dbNeighborhood.District?.name}";
            }
        }

        // Tüm kategorileri belleğe yükleyelim (Mutfak filtresi ve eşleştirme için)
        var categoriesMap = await _db.Categories.ToDictionaryAsync(c => c.Id, c => c.Name);

        // 4. HİZMET VEREN RESTORANLARI FİLTRELE
        if (targetNeighborhoodId.HasValue)
        {
            var servingRestaurantsInfo = await _db.RestaurantNeighborhoods
                .Where(rn => rn.NeighborhoodId == targetNeighborhoodId.Value && rn.IsActive)
                .Select(rn => new { rn.RestaurantId, rn.MinBasketAmount })
                .ToListAsync();

            var servingRestaurantIds = servingRestaurantsInfo.Select(x => x.RestaurantId).ToList();
            var minBasketMap = servingRestaurantsInfo.ToDictionary(x => x.RestaurantId, x => x.MinBasketAmount);

            var filteredMenus = await menusQuery
                .Where(m => m.Restaurant != null && !m.Restaurant.Deleted &&
                            servingRestaurantIds.Contains(m.Restaurant!.Id))
                .Select(m => new MenuModel
                {
                    menu = m,
                    restaurants = m.Restaurant,
                    fiyatlar = m.Prices!.FirstOrDefault(),
                    district = m.Restaurant != null ? m.Restaurant.District : null,
                    province = m.Restaurant != null ? m.Restaurant.Province : null
                }).ToListAsync();

            // Bellekte mutfak bilgilerini ve minimum sepet tutarını eşleştir
            foreach (var item in filteredMenus)
            {
                if (item.restaurants != null)
                {
                    item.categoryId = item.restaurants.CuisineType;
                    item.categoryName = categoriesMap.TryGetValue(item.restaurants.CuisineType, out var catName) ? catName : "Diğer";
                    item.MinBasketAmount = minBasketMap.TryGetValue(item.restaurants.Id, out var minAmt) ? minAmt : 0;
                }
            }

            ViewBag.HasServingRestaurants = filteredMenus.Any();
            if (!filteredMenus.Any())
            {
                ViewBag.NoServingRestaurantsMessage =
                    $"Üzgünüz, seçtiğiniz konuma ({ViewBag.SelectedNeighborhoodName}) şu an hizmet veren aktif restoran bulunamadı.";
            }

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("~/Views/Restaurants/Restaurant.cshtml", filteredMenus);
            }

            return View(filteredMenus);
        }

        // 5. KONUM YOKSA TÜMÜNÜ GÖSTER
        if (!string.IsNullOrEmpty(search))
        {
            menusQuery = menusQuery.Where(m => m.MenuName != null && m.MenuName.ToLower().Contains(search.ToLower()));
        }

        var allMenus = await menusQuery
            .Where(m => m.Restaurant != null && !m.Restaurant.Deleted)
            .Select(m => new MenuModel
            {
                menu = m,
                restaurants = m.Restaurant,
                fiyatlar = m.Prices!.FirstOrDefault(),
                district = m.Restaurant != null ? m.Restaurant.District : null,
                province = m.Restaurant != null ? m.Restaurant.Province : null
            }).OrderBy(m => m.menu == null ? null : m.menu.MenuName).ToListAsync();

        // Bellekte en düşük minimum sepet tutarlarını getirelim
        var fallbackMinBasketMap = await _db.RestaurantNeighborhoods
            .Where(rn => rn.IsActive)
            .GroupBy(rn => rn.RestaurantId)
            .Select(g => new { RestaurantId = g.Key, MinAmount = g.Min(rn => rn.MinBasketAmount) })
            .ToDictionaryAsync(x => x.RestaurantId, x => x.MinAmount);

        // Bellekte mutfak bilgilerini ve minimum sepet tutarını eşleştir
        foreach (var item in allMenus)
        {
            if (item.restaurants != null)
            {
                item.categoryId = item.restaurants.CuisineType;
                item.categoryName = categoriesMap.TryGetValue(item.restaurants.CuisineType, out var catName) ? catName : "Diğer";
                item.MinBasketAmount = fallbackMinBasketMap.TryGetValue(item.restaurants.Id, out var minAmt) ? minAmt : 0;
            }
        }

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return PartialView("~/Views/Restaurants/Restaurant.cshtml", allMenus);
        }

        return View(allMenus);
    }

    [HttpPost]
    public async Task<IActionResult> ToggleFavorite(int restaurantId)
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (!customerId.HasValue)
        {
            return Json(new { success = false, message = "Beğenmek için lütfen önce giriş yapın." });
        }

        try
        {
            var restaurant = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId);
            if (restaurant == null)
            {
                return Json(new { success = false, message = "Restoran bulunamadı." });
            }

            var favorite = await _db.CustomerFavorites
                .FirstOrDefaultAsync(f => f.CustomerId == customerId.Value && f.RestaurantId == restaurantId);

            bool isFavoriteNow;
            if (favorite != null)
            {
                // Zaten beğenilmişse, beğeniyi kaldır (Unlike)
                _db.CustomerFavorites.Remove(favorite);
                restaurant.LikesCount = Math.Max(0, restaurant.LikesCount - 1);
                isFavoriteNow = false;
            }
            else
            {
                // Beğenilmemişse, beğeni ekle (Like)
                var newFavorite = new CustomerFavorites
                {
                    CustomerId = customerId.Value,
                    RestaurantId = restaurantId
                };
                await _db.CustomerFavorites.AddAsync(newFavorite);
                restaurant.LikesCount += 1;
                isFavoriteNow = true;
            }

            // Puanı güncelle (ID bazlı varsayılanı likes count ile arttırıp 5.0'a sınırlıyoruz)
            double baseRating = 4.0 + (restaurant.Id * 3) % 10 * 0.1;
            restaurant.Rating = Math.Min(5.0, baseRating + (restaurant.LikesCount * 0.1));

            await _db.SaveChangesAsync();

            return Json(new { 
                success = true, 
                isFavorite = isFavoriteNow, 
                likesCount = restaurant.LikesCount, 
                rating = restaurant.Rating.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) 
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = "Bir hata oluştu: " + ex.Message });
        }
    }

    public async Task<IActionResult> Menu(int restaurantId)
    {
        var restaurant = await _db.Restaurants
            .Include(r => r.District)
            .Include(r => r.Province)
            .FirstOrDefaultAsync(r => r.Id == restaurantId);

        if (restaurant == null)
        {
            return NotFound();
        }

        // İlgili menüleri, fiyatları ve YENİ eklediğimiz seçenek gruplarını ve seçenekleri
        // tek bir sorguda verimli bir şekilde çekiyoruz.
        var menus = await _db.Menus
            .Where(m => m.RestaurantId == restaurantId && m.IsActive && !m.Deleted)
            .Include(m => m.Prices)
            .Include(m => m.MenuOptionGroups)      // Seçenek gruplarını dahil et
                .ThenInclude(g => g.MenuOptions) // Her grubun seçeneklerini dahil et
            .AsSplitQuery() // Performans uyarısını gidermek için bu satırı ekleyin. // NOT: Bu satır MenuOptionGroups.cs dosyasındaki düzeltme ile çalışır hale gelecektir.
            .ToListAsync(); 

        // Menülere ait kategori isimlerini ayrıca çekip bir sözlüğe atıyoruz.
        var categoryIds = menus.Where(m => m.CategoryId.HasValue).Select(m => m.CategoryId.Value).Distinct();
        var categories = await _db.Categories
            .Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name);

        // İlgili restoranın minimum sepet tutarını çekelim
        var restaurantMinBasket = await _db.RestaurantNeighborhoods
            .Where(rn => rn.RestaurantId == restaurantId && rn.IsActive)
            .Select(rn => (decimal?)rn.MinBasketAmount)
            .FirstOrDefaultAsync() ?? 0;

        // Çektiğimiz verileri View'in beklediği MenuModel listesine dönüştürüyoruz.
        var menuModels = menus.Select(m => new MenuModel
        {
            menu = m, // Bu nesne artık seçenek gruplarını ve seçenekleri de içeriyor.
            categoryId = m.CategoryId,
            categoryName = m.CategoryId.HasValue && categories.ContainsKey(m.CategoryId.Value) ? categories[m.CategoryId.Value] : "Diğer",
            fiyatlar = m.Prices.Any() ? m.Prices.OrderByDescending(p => p.CreateDate).FirstOrDefault() : null,
            restaurants = restaurant,
            MinBasketAmount = restaurantMinBasket
        }).ToList();

        ViewBag.Restaurant = restaurant;
        return View("~/Views/Menus/Menu.cshtml", menuModels);
    }

    [HttpPost]
    public async Task<JsonResult> SendOtp([FromBody] OtpRequest request)
    {
        if (string.IsNullOrEmpty(request?.PhoneNumber))
        {
            return Json(new { success = false, message = "Telefon numarası geçersiz." });
        }

        var code = _smsService.GenerateOtpCode(); // Normalde rastgele kod üret
        bool smsSentSuccessfully = false;
        string? errorMessage = null;

        // Özel test numarası için SMS göndermeyi atla ve OTP'yi '1' olarak ayarla
        if (request.PhoneNumber == "05313064691") // Belirtilen özel numara
        {
            code = "111111"; // Test için OTP'yi '1' olarak ayarla
            smsSentSuccessfully = true; // SMS gönderilmiş gibi davran
            Console.WriteLine($"TEST MODE: OTP '1' for {request.PhoneNumber} (SMS skipped)"); // Konsola bilgi yaz
        }
        else
        {
            var result = await _smsService.SendOtpAsync(request.PhoneNumber, code);
            smsSentSuccessfully = result.success;
            errorMessage = result.message;
        }

        if (smsSentSuccessfully)
        {
            HttpContext.Session.SetString("RestoranOtp", code);
            HttpContext.Session.SetString("VerifiedPhone", request.PhoneNumber); // For checkout reference
            return Json(new { success = true, message = "Doğrulama kodu gönderildi." });
        }

        return Json(new { success = false, message = errorMessage ?? "Doğrulama kodu gönderilemedi." });
    }

    [HttpPost]
    public async Task<JsonResult> VerifyOtp([FromBody] OtpVerifyRequest request)
    {
        if (string.IsNullOrEmpty(request?.Code))
        {
            return Json(new { success = false, message = "Lütfen kodu girin." });
        }

        var savedCode = HttpContext.Session.GetString("RestoranOtp");
        if (string.IsNullOrEmpty(savedCode))
        {
            return Json(new { success = false, message = "Kodun süresi dolmuş veya geçersiz. Lütfen tekrar deneyin." });
        }

        if (savedCode == request.Code)
        {
            // Clear the OTP code from session so it cannot be reused
            HttpContext.Session.Remove("RestoranOtp");
            HttpContext.Session.SetString("IsPhoneVerified", "true");

            // Müşteri daha önce kayıtlıysa bilgilerini Session'a alarak otomatik oturum aç
            var phone = HttpContext.Session.GetString("VerifiedPhone");
            if (!string.IsNullOrEmpty(phone))
            {
                var customer = await _db.Customers.Include(c => c.customerAddresses)
                    .FirstOrDefaultAsync(c => c.MobilePhone == phone && c.Status);
                
                if (customer == null)
                {
                    // Otomatik kayıt et (Yeni müşteri oluştur)
                    customer = new Customers
                    {
                        FullName = "Yeni Üye",
                        MobilePhone = phone,
                        Status = true,
                        CreatedDate = DateTime.Now
                    };
                    await _db.Customers.AddAsync(customer);
                    await _db.SaveChangesAsync();
                }

                HttpContext.Session.SetInt32("CustomerId", customer.Id);
                var firstName = customer.FullName?.Split(' ').FirstOrDefault() ?? "";
                HttpContext.Session.SetString("CustomerName", firstName);
                HttpContext.Session.SetString("IsNewUser", (customer.FullName == "Yeni Üye" || string.IsNullOrWhiteSpace(customer.FullName)) ? "true" : "false");
            }

            var isNew = HttpContext.Session.GetString("IsNewUser") == "true";
            return Json(new { success = true, message = "Doğrulama başarılı.", isNewUser = isNew });
        }

        return Json(new { success = false, message = "Girdiğiniz kod hatalı." });
    }

    [HttpPost]
    public async Task<JsonResult> SendEmailOtp([FromBody] EmailOtpRequest request)
    {
        if (string.IsNullOrEmpty(request?.Email))
        {
            return Json(new { success = false, message = "Lütfen geçerli bir e-posta adresi girin." });
        }

        // Generate 6 digit code
        var random = new Random();
        var code = random.Next(100000, 999999).ToString();

        // Print to Console/Logs for debugging/test purposes
        Console.WriteLine($"[EMAIL OTP] Code for {request.Email} is: {code}");

        // SMTP Mail Send Logic
        bool emailSent = false;
        string smtpError = "";
        try
        {
            var smtpServer = _configuration["EmailSettings:SmtpServer"];
            var portStr = _configuration["EmailSettings:Port"];
            var senderEmail = _configuration["EmailSettings:SenderEmail"];
            var senderPassword = _configuration["EmailSettings:SenderPassword"];
            var enableSslStr = _configuration["EmailSettings:EnableSsl"];

            if (!string.IsNullOrEmpty(smtpServer) && !string.IsNullOrEmpty(senderEmail) && !string.IsNullOrEmpty(senderPassword))
            {
                int port = int.TryParse(portStr, out int p) ? p : 587;
                bool enableSsl = !string.IsNullOrEmpty(enableSslStr) && bool.TryParse(enableSslStr, out bool ssl) ? ssl : true;

                using (var smtpClient = new System.Net.Mail.SmtpClient(smtpServer, port))
                {
                    smtpClient.Credentials = new System.Net.NetworkCredential(senderEmail, senderPassword);
                    smtpClient.EnableSsl = enableSsl;

                    var mailMessage = new System.Net.Mail.MailMessage();
                    mailMessage.From = new System.Net.Mail.MailAddress(senderEmail, "AlpaslanYemek");
                    mailMessage.To.Add(request.Email);
                    mailMessage.Subject = "AlpaslanYemek E-posta Doğrulama Kodu";
                    mailMessage.Body = $"Merhaba,\n\nAlpaslanYemek hesabınız için e-posta doğrulama kodunuz: {code}\n\nKeyifli alışverişler dileriz!";
                    mailMessage.IsBodyHtml = false;

                    await smtpClient.SendMailAsync(mailMessage);
                    emailSent = true;
                }
            }
            else
            {
                smtpError = "SMTP ayarları appsettings.json dosyasında yapılandırılmamış.";
            }
        }
        catch (Exception ex)
        {
            smtpError = ex.Message;
            Console.WriteLine($"[EMAIL OTP ERROR] Could not send email via SMTP: {ex}");
        }

        HttpContext.Session.SetString("EmailOtp", code);
        HttpContext.Session.SetString("PendingEmail", request.Email);

        if (emailSent)
        {
            return Json(new { 
                success = true, 
                message = "Doğrulama kodu e-postanıza gönderildi. Lütfen gelen kutunuzu kontrol edin.",
                code = code
            });
        }
        else
        {
            return Json(new { 
                success = false, 
                message = $"E-posta gönderilemedi ({smtpError}). Lütfen appsettings.json içerisindeki EmailSettings alanını kendi SMTP bilgilerinizle güncelleyin.",
                code = code // Still return code so development / testing is not blocked
            });
        }
    }

    [HttpPost]
    public async Task<JsonResult> VerifyEmailOtp([FromBody] EmailOtpVerifyRequest request)
    {
        if (string.IsNullOrEmpty(request?.Code))
        {
            return Json(new { success = false, message = "Lütfen doğrulama kodunu girin." });
        }

        var savedCode = HttpContext.Session.GetString("EmailOtp");
        var pendingEmail = HttpContext.Session.GetString("PendingEmail");

        if (string.IsNullOrEmpty(savedCode) || string.IsNullOrEmpty(pendingEmail))
        {
            return Json(new { success = false, message = "Doğrulama oturumu süresi dolmuş. Lütfen tekrar deneyin." });
        }

        if (savedCode == request.Code)
        {
            // Clean up session
            HttpContext.Session.Remove("EmailOtp");
            HttpContext.Session.Remove("PendingEmail");

            // Update email in Database
            var customerId = HttpContext.Session.GetInt32("CustomerId");
            if (customerId.HasValue)
            {
                var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == customerId.Value && c.Status);
                if (customer != null)
                {
                    customer.Email = pendingEmail;
                    await _db.SaveChangesAsync();
                    return Json(new { success = true, message = "E-posta adresiniz başarıyla güncellendi." });
                }
            }
            return Json(new { success = false, message = "Oturum açmış kullanıcı bulunamadı." });
        }

        return Json(new { success = false, message = "Girdiğiniz doğrulama kodu hatalı." });
    }


    public async Task<IActionResult> CheckoutLogin(int restaurantId)
    {
        var restaurant = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId);
        ViewBag.RestaurantName = restaurant?.RestaurantName ?? "Restoran";

        ViewBag.RestaurantId = restaurantId;
        return View();
    }

    public async Task<IActionResult> MyOrders()
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var dbOrders = await _db.Orders
            .Include(o => o.Restaurant)
            .Include(o => o.CustomerAddress) // Adres nesnesini dahil et
                .ThenInclude(ca => ca.District) // Adres üzerinden ilçeyi dahil et
            .Include(o => o.CustomerAddress) // Tekrar siparişten başlayarak
                .ThenInclude(ca => ca.Province) // Adres üzerinden ili dahil et
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.CreatedDate)
            .ToListAsync();

        var orderIds = dbOrders.Select(o => o.Id).ToList();

        // İSTEK: Siparişlerin en güncel durumlarını OrderHistoryStatus tablosundan çek
        var historyRecords = await _db.OrderHistoryStatus
            .Where(h => orderIds.Contains(h.OrderId))
            .ToListAsync();
            
        var orderStatuses = await _db.OrderStatuses.ToListAsync();

        var latestStatuses = historyRecords
            .GroupBy(h => h.OrderId)
            .Select(g => g.OrderByDescending(h => h.Date).First())
            .Join(
                orderStatuses,
                history => history.Status,
                status => status.Id,
                (history, status) => new {
                    history.OrderId,
                    OrderStatusId = status.Id,
                    StatusName = status.Name
                })
            .ToDictionary(s => s.OrderId);

        var orderItems = await _db.OrderItems
            .Include(oi => oi.Menu)
            .Include(oi => oi.OrderItemOptions) // DÜZELTME: Her sipariş kaleminin seçilmiş opsiyonlarını da çek.
            .Where(oi => orderIds.Contains(oi.OrderId))
            .ToListAsync();

        var viewModel = new MyOrdersViewModel();

        foreach (var order in dbOrders)
        {
            var items = orderItems.Where(oi => oi.OrderId == order.Id).Select(oi => new MyOrderItemDto // DÜZELTME: Opsiyonları da DTO'ya doldur.
            {
                Quantity = oi.Quantity,
                MenuName = oi.Menu?.MenuName,
                MenuDescription = oi.Menu?.Description,
                ImagePath = oi.Menu?.LogoPath,
                Options = oi.OrderItemOptions.Select(opt => new MyOrderItemOptionDto
                {
                    OptionName = opt.OptionName,
                    PriceAdjustment = opt.PriceAdjustment
                }).ToList()
            }).ToList();

            var statusInfo = latestStatuses.ContainsKey(order.Id) ? latestStatuses[order.Id] : null;
            var currentStatusId = statusInfo?.OrderStatusId ?? order.OrderStatusId;

            DateTime? finalStatusDate = null;
            if (currentStatusId == 4 || currentStatusId == 5)
            {
                // Sipariş tamamlandı (4) veya iptal edildiyse (5), bu statülerin en son tarihli logunu al.
                finalStatusDate = historyRecords
                    .Where(h => h.OrderId == order.Id && h.Status == currentStatusId)
                    .OrderByDescending(h => h.Date)
                    .FirstOrDefault()?.Date;
            }

            var statusHistoryDict = historyRecords
                .Where(h => h.OrderId == order.Id)
                .GroupBy(h => h.Status)
                .ToDictionary(g => g.Key, g => g.OrderBy(h => h.Date).First().Date.ToString("HH:mm"));

            if (!statusHistoryDict.ContainsKey(1))
            {
                statusHistoryDict[1] = order.CreatedDate.ToString("HH:mm");
            }

            var orderDto = new MyOrderDto
            {
                OrderId = order.Id,
                CreatedDate = order.CreatedDate,
                FinalStatusDate = finalStatusDate,
                RestaurantName = order.Restaurant?.RestaurantName,
                RestaurantPhone = order.Restaurant?.Phone,
                DeliveryAddress = order.CustomerAddress?.AddressDetail,
                DistrictName = order.CustomerAddress?.District?.name,
                ProvinceName = order.CustomerAddress?.Province?.name,
                CustomerNote = order.CustomerNote,
                TotalPrice = order.TotalPrice,
                OrderStatusId = currentStatusId,
                OrderStatusName = statusInfo?.StatusName, // Anlık durumu ata
                Items = items,
                StatusHistory = statusHistoryDict
            };

            // Aktif/Pasif ayrımını en güncel duruma göre yap (1:Oluşturuldu, 2:Onay Bekliyor, 3:Onaylandı/Yolda)
            if (currentStatusId >= 1 && currentStatusId <= 3)
            {
                viewModel.ActiveOrders.Add(orderDto);
            }
            else
            {
                viewModel.PassiveOrders.Add(orderDto);
            }
        }

        // FALLBACK: OrderHistoryStatus'ta kaydı olmayan eski siparişler için durum adını DB'den doldur
        var ordersWithMissingStatus = viewModel.ActiveOrders.Concat(viewModel.PassiveOrders).Where(o => string.IsNullOrEmpty(o.OrderStatusName)).ToList();
        if (ordersWithMissingStatus.Any())
        {
            var statusIds = ordersWithMissingStatus.Select(o => o.OrderStatusId).Distinct().ToList();
            var statusNames = await _db.OrderStatuses.Where(s => statusIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            ordersWithMissingStatus.ForEach(o => o.OrderStatusName = statusNames.ContainsKey(o.OrderStatusId) ? statusNames[o.OrderStatusId] : "Bilinmiyor");
        }

        return View("~/Views/Home/MyOrders.cshtml", viewModel);
    }

    [HttpPost]
    public async Task<JsonResult> GetOrderUpdates([FromBody] List<int> orderIds)
    {
        if (orderIds == null || !orderIds.Any())
        {
            return Json(new { success = false, message = "No order IDs provided." });
        }

        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return Json(new { success = false, message = "User not authenticated." });
        }

        var orders = await _db.Orders
            .Include(o => o.Restaurant)
            .Where(o => orderIds.Contains(o.Id) && o.CustomerId == customerId)
            .Select(o => new { o.Id, o.CreatedDate, RestaurantPhone = o.Restaurant != null ? o.Restaurant.Phone : null })
            .ToListAsync();

        var validOrderIds = orders.Select(o => o.Id).ToList();
        if (!validOrderIds.Any())
        {
            return Json(new { success = true, updates = new List<object>() });
        }

        // İSTEK: Sipariş durumunu anlık olarak OrderHistoryStatus tablosundan al.
        // Bu sorgu, her sipariş için OrderHistoryStatus tablosundaki en son tarihli kaydı bulur.
        var historyRecords = await _db.OrderHistoryStatus
            .Where(h => validOrderIds.Contains(h.OrderId))
            .ToListAsync();

        var orderStatuses = await _db.OrderStatuses.ToListAsync();

        var latestStatuses = historyRecords
            .GroupBy(h => h.OrderId)
            .Select(g => g.OrderByDescending(h => h.Date).First())
            .Join(
                orderStatuses, // Durum isimlerini almak için OrderStatus tablosuyla birleştir.
                history => history.Status,
                status => status.Id,
                (history, status) => new
                {
                    OrderId = history.OrderId,
                    OrderStatusId = history.Status,
                    OrderStatusName = status.Name,
                    StatusDate = history.Date
                })
            .ToList();

        // Sonuçları birleştirerek JS tarafına gönderilecek modeli oluştur.
        var results = orders.Select(order =>
        {
            var statusInfo = latestStatuses.FirstOrDefault(s => s.OrderId == order.Id);
            var orderStatusId = statusInfo?.OrderStatusId ?? 0; // Eğer geçmişte durum yoksa 0 ata.
            var isActive = orderStatusId >= 1 && orderStatusId <= 3;
            
            string? finalStatusDateStr = null;
            if (!isActive && (orderStatusId == 4 || orderStatusId == 5))
            {
                finalStatusDateStr = statusInfo?.StatusDate.ToString("dd.MM.yyyy HH:mm");
            }

            var statusHistoryDict = historyRecords
                .Where(h => h.OrderId == order.Id)
                .GroupBy(h => h.Status)
                .ToDictionary(g => g.Key.ToString(), g => g.OrderBy(h => h.Date).First().Date.ToString("HH:mm"));

            if (!statusHistoryDict.ContainsKey("1"))
            {
                statusHistoryDict["1"] = order.CreatedDate.ToString("HH:mm");
            }

            return new
            {
                OrderId = order.Id,
                OrderStatusId = orderStatusId,
                OrderStatusName = statusInfo?.OrderStatusName ?? "Durum Bekleniyor",
                RestaurantPhone = order.RestaurantPhone,
                IsActive = isActive,
                FinalStatusDateStr = finalStatusDateStr,
                StatusHistory = statusHistoryDict
            };
        });

        return Json(new { success = true, updates = results });
    }

    public async Task<IActionResult> Checkout(int restaurantId)
    {
        if (HttpContext.Session.GetString("IsPhoneVerified") != "true")
        {
            return RedirectToAction("CheckoutLogin", new { restaurantId = restaurantId }); // Basic protection
        }

        if (HttpContext.Session.GetString("IsNewUser") == "true")
        {
            TempData["ProfileMessage"] = "Sipariş verebilmek için lütfen adınızı ve soyadınızı girin.";
            return RedirectToAction("MyAccount", "Home");
        }

        var restaurant = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId);
        ViewBag.RestaurantName = restaurant?.RestaurantName ?? "Restoran";

        ViewBag.RestaurantId = restaurantId;
        ViewBag.GoogleMapsApiKey = _configuration["GoogleMaps:ApiKey"];

        // Eğer mevcut müşteri varsa bilgilerini formda göstermek için ViewBag'e aktar
        var phone = HttpContext.Session.GetString("VerifiedPhone");
        if (!string.IsNullOrEmpty(phone))
        {
            ViewBag.CurrentCustomer = await _db.Customers
                .Include(c => c.customerAddresses)
                        .ThenInclude(a => a.Province)
                    .Include(c => c.customerAddresses)
                        .ThenInclude(a => a.District)
                    .Include(c => c.customerAddresses)
                        .ThenInclude(a => a.Neighborhood)
                .FirstOrDefaultAsync(c => c.MobilePhone == phone && c.Status);
            
            

        }

        return View();
    }

    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<JsonResult> DeleteAddress(int addressId)
    {
        var phone = HttpContext.Session.GetString("VerifiedPhone");
        if (string.IsNullOrEmpty(phone))
        {
            return Json(new { success = false, message = "Oturum süresi dolmuş, lütfen tekrar giriş yapın." });
        }

        try
        {
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.MobilePhone == phone && c.Status);
            if (customer == null) return Json(new { success = false, message = "Müşteri bulunamadı." });

            // EF Core'un veritabanından dönen "NULL" kolonları okurken çökmesini (Data is Null hatası)
            // engellemek için, entity'i okuyup kaydetmek yerine doğrudan Raw SQL Update yapıyoruz.
            await _db.Database.ExecuteSqlRawAsync(
                "UPDATE CustomerAddresses SET Status = {0}, IsDefault = {1}, UpdatedDate = {2} WHERE Id = {3} AND CustomerId = {4}",
                false, false, DateTime.Now, addressId, customer.Id);

            return Json(new { success = true, message = "Adres başarıyla silindi." });
        }
        catch (Exception ex)
        {
            var detailMsg = ex.InnerException?.Message ?? ex.Message;
            return Json(new { success = false, message = "Adres silinirken hata oluştu.", detail = detailMsg });
        }
    }

    [HttpPost]
    public async Task<JsonResult> SetDefaultAddress(int addressId)
    {
        var phone = HttpContext.Session.GetString("VerifiedPhone");
        if (string.IsNullOrEmpty(phone))
        {
            return Json(new { success = false, message = "Oturum süresi dolmuş." });
        }

        try
        {
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.MobilePhone == phone && c.Status);

            if (customer == null)
                return Json(new { success = false, message = "Müşteri bulunamadı." });

            // Data is Null hatalarını baypas etmek için aynı Raw SQL yöntemini kullanıyoruz.
            await _db.Database.ExecuteSqlRawAsync(
                "UPDATE CustomerAddresses SET IsDefault = {0}, AddressTitle = {1} WHERE CustomerId = {2} AND Status = {3}",
                false, "Sipariş Adresi", customer.Id, true);
                
            await _db.Database.ExecuteSqlRawAsync(
                "UPDATE CustomerAddresses SET IsDefault = {0}, AddressTitle = {1} WHERE Id = {2} AND CustomerId = {3}",
                true, "Varsayılan Adres", addressId, customer.Id);

            return Json(new { success = true, message = "Varsayılan adres güncellendi." });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = "Adres güncellenirken hata oluştu.", detail = ex.Message });
        }
    }

    [HttpPost]
    public async Task<JsonResult> SaveAddress([FromBody] SaveAddressDto request)
    {
        var phone = HttpContext.Session.GetString("VerifiedPhone");
        if (string.IsNullOrEmpty(phone)) return Json(new { success = false, message = "Oturum süresi dolmuş." });

        try
        {
            var customer = await _db.Customers.Include(c => c.customerAddresses).FirstOrDefaultAsync(c => c.MobilePhone == phone && c.Status);
            if (customer == null)
            {
                customer = new Customers
                {
                    FullName = $"{request.Name} {request.Surname}",
                    MobilePhone = phone,
                    CreatedDate = DateTime.Now,
                    Status = true
                };
                _db.Customers.Add(customer);
                await _db.SaveChangesAsync();
            }
            else
            {
                customer.FullName = $"{request.Name} {request.Surname}";
                _db.Entry(customer).State = EntityState.Modified;
            }

            int provinceId = 1, districtId = 1, neighborhoodId = 1;
            string finalStreetName = "Belirtilmedi"; string? finalAvenueName = null;

            if (request.Location != null)
            {
                string rawStreet = request.Location.Street ?? "";
                string rawStreetLower = rawStreet.ToLower(new CultureInfo("tr-TR"));
                bool hasCadde = rawStreetLower.Contains("cad") || rawStreetLower.Contains("bulvar");
                bool hasSokak = rawStreetLower.Contains("sok") || rawStreetLower.Contains(" sk");

                if (hasCadde && !hasSokak) { finalAvenueName = rawStreet; finalStreetName = "Belirtilmedi"; }
                else if (hasSokak && !hasCadde) { finalStreetName = rawStreet; finalAvenueName = null; }
                else { finalStreetName = string.IsNullOrWhiteSpace(rawStreet) ? "Belirtilmedi" : rawStreet; }

                var cleanProvince = request.Location.Province?.Trim();
                if (!string.IsNullOrEmpty(cleanProvince))
                {
                    var province = await _db.provinces.FirstOrDefaultAsync(p => p.name != null && (p.name.Contains(cleanProvince) || cleanProvince.Contains(p.name)));
                    if (province != null)
                    {
                        provinceId = province.id;
                        var cleanDistrict = request.Location.District?.Trim();
                        if (!string.IsNullOrEmpty(cleanDistrict))
                        {
                            var district = await _db.district.FirstOrDefaultAsync(d => d.province_id == provinceId && d.name != null && (d.name.Contains(cleanDistrict) || cleanDistrict.Contains(d.name)));
                            if (district != null)
                            {
                                districtId = district.id ?? 1;
                                var cleanNeighborhood = request.Location.Neighborhood?.Replace(" Mahallesi", "").Replace(" Mah.", "").Replace(" Mh.", "").Trim();
                                if (!string.IsNullOrEmpty(cleanNeighborhood))
                                {
                                    var neighborhood = await _db.neighborhoods.FirstOrDefaultAsync(n => n.district_id == districtId && n.name != null && (n.name.Contains(cleanNeighborhood) || cleanNeighborhood.Contains(n.name)));
                                    if (neighborhood != null) neighborhoodId = neighborhood.id;
                                }
                            }
                        }
                    }
                }
            }

            // Eski adresleri Varsayılan olmaktan çıkartıyoruz
            if (customer.customerAddresses != null)
            {
                foreach (var a in customer.customerAddresses)
                {
                    a.IsDefault = false;
                    if (a.AddressTitle == "Varsayılan Adres") a.AddressTitle = "Sipariş Adresi";
                }
            }

            // Eğer güncelleme isteğiyse (AddressId varsa ve mevcut adres bulunursa)
            if (request.AddressId.HasValue && request.AddressId.Value > 0 && customer.customerAddresses != null)
            {
                var existingAddress = customer.customerAddresses.FirstOrDefault(a => a.Id == request.AddressId.Value);
                if (existingAddress != null)
                {
                    existingAddress.ProvinceId = provinceId;
                    existingAddress.DistrictId = districtId;
                    existingAddress.NeighborhoodId = neighborhoodId;
                    existingAddress.AddressDetail = request.Location?.FullAddress ?? existingAddress.AddressDetail;
                    existingAddress.StreetName = finalStreetName;
                    existingAddress.AvenueName = finalAvenueName ?? request.Location?.Avenue;
                    existingAddress.BuildingNo = request.BuildingNo;
                    existingAddress.FloorNo = request.FloorNo;
                    existingAddress.ApartmentNo = request.ApartmentNo;
                    existingAddress.Company = request.Company;
                    existingAddress.CustomerNote = request.CustomerNote;

                    if (request.Location?.Lat != null) existingAddress.Latitude = request.Location.Lat;
                    if (request.Location?.Lon != null) existingAddress.Longitude = request.Location.Lon;
                    existingAddress.AddressTitle = "Varsayılan Adres";
                    existingAddress.IsDefault = true;
                    existingAddress.UpdatedDate = DateTime.Now;

                    _db.Entry(existingAddress).State = EntityState.Modified;
                    await _db.SaveChangesAsync();

                    var updatedAddresses = await _db.CustomerAddresses
                        .Where(a => a.CustomerId == customer.Id && a.Status == true)
                        .Include(a => a.Province).Include(a => a.District).Include(a => a.Neighborhood)
                        .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.UpdatedDate)
                        .Select(a => new {
                            a.Id, a.AddressTitle, a.AddressDetail, a.BuildingNo, a.FloorNo, a.ApartmentNo,
                            a.Company, a.CustomerNote, a.IsDefault, a.Latitude, a.Longitude,
                            ProvinceName = a.Province != null ? a.Province.name : "",
                            DistrictName = a.District != null ? a.District.name : "",
                            NeighborhoodName = a.Neighborhood != null ? a.Neighborhood.name : "",
                            CustomerFullName = customer.FullName
                        }).ToListAsync();

                    var selectedAddress = updatedAddresses.FirstOrDefault(a => a.Id == existingAddress.Id);

                    return Json(new { 
                        success = true, 
                        message = "Adres başarıyla güncellendi.", 
                        addresses = updatedAddresses, 
                        selectedAddress = selectedAddress 
                    });
                }
            }

            var newAddress = new CustomerAddresses
            {
                CustomerId = customer.Id,
                ProvinceId = provinceId,
                DistrictId = districtId,
                NeighborhoodId = neighborhoodId,
                AddressDetail = request.Location?.FullAddress ?? "",
                StreetName = finalStreetName,
                AvenueName = finalAvenueName ?? request.Location?.Avenue,
                BuildingNo = request.BuildingNo,
                FloorNo = request.FloorNo,
                ApartmentNo = request.ApartmentNo,
                Latitude = request.Location?.Lat,
                Longitude = request.Location?.Lon,
                AddressTitle = "Varsayılan Adres",
                IsDefault = true,
                Status = true,
                CreatedDate = DateTime.Now,
                Company = request.Company,
                CustomerNote = request.CustomerNote
            };

            _db.CustomerAddresses.Add(newAddress);
            await _db.SaveChangesAsync();

            var createdAddresses = await _db.CustomerAddresses
                .Where(a => a.CustomerId == customer.Id && a.Status == true)
                .Include(a => a.Province).Include(a => a.District).Include(a => a.Neighborhood)
                .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.UpdatedDate)
                .Select(a => new {
                    a.Id, a.AddressTitle, a.AddressDetail, a.BuildingNo, a.FloorNo, a.ApartmentNo,
                    a.Company, a.CustomerNote, a.IsDefault, a.Latitude, a.Longitude,
                    ProvinceName = a.Province != null ? a.Province.name : "",
                    DistrictName = a.District != null ? a.District.name : "",
                    NeighborhoodName = a.Neighborhood != null ? a.Neighborhood.name : "",
                    CustomerFullName = customer.FullName
                }).ToListAsync();

            var selectedCreatedAddress = createdAddresses.FirstOrDefault(a => a.Id == newAddress.Id);

            return Json(new
            {
                success = true,
                message = "Adres başarıyla kaydedildi.",
                addresses = createdAddresses,
                selectedAddress = selectedCreatedAddress
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = "Adres kaydedilirken hata oluştu.", detail = ex.InnerException?.Message ?? ex.Message });
        }
    }

    public class SaveAddressDto
    {
        public int? AddressId { get; set; }
        public string? Name { get; set; }
        public string? Surname { get; set; }
        public string? BuildingNo { get; set; }
        public string? FloorNo { get; set; }
        public string? ApartmentNo { get; set; }
        public string? Company { get; set; }
        public string? CustomerNote { get; set; }
        public AddressLocationDto? Location { get; set; }
    }

    public class AddressLocationDto
    {
        public string? FullAddress { get; set; }
        public string? Province { get; set; }
        public string? District { get; set; }
        public string? Neighborhood { get; set; }
        public string? Street { get; set; }
        public string? Avenue { get; set; }
        public double? Lat { get; set; }
        public double? Lon { get; set; }
    }

    [HttpPost]
    public async Task<JsonResult> PlaceOrder([FromBody] OrderRequest request)
    {
        // 1. Temel Doğrulamalar
        if (request == null || request.Items == null || !request.Items.Any())
        {
            return Json(new { success = false, message = "Sipariş verileri geçersiz." });
        }

        var phone = HttpContext.Session.GetString("VerifiedPhone");
        if (string.IsNullOrEmpty(phone))
        {
            return Json(new { success = false, message = "Oturum süresi dolmuş, lütfen tekrar giriş yapın." });
        }

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Surname))
        {
            return Json(new { success = false, message = "Lütfen ad ve soyad alanlarını doldurun." });
        }
        if (request.Name.Trim().Equals("Yeni", StringComparison.OrdinalIgnoreCase) && request.Surname.Trim().Equals("Üye", StringComparison.OrdinalIgnoreCase))
        {
            return Json(new { success = false, message = "Lütfen geçerli bir ad ve soyad girin." });
        }

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // 2. Müşteriyi Bul veya Oluştur
            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.MobilePhone == phone && c.Status);
            if (customer == null)
            {
                customer = new Customers
                {
                    FullName = $"{request.Name} {request.Surname}",
                    MobilePhone = phone,
                    CreatedDate = DateTime.Now,
                    Status = true
                };
                _db.Customers.Add(customer);
                await _db.SaveChangesAsync();
            }
            else
            {
                customer.FullName = $"{request.Name} {request.Surname}";
                _db.Entry(customer).State = EntityState.Modified;
            }

            // 3. Adres İşlemleri ve Atanan Adres ID'sini Alma
            int provinceId = 0, districtId = 0, neighborhoodId = 0;
            string finalStreetName = "Belirtilmedi";
            string? finalAvenueName = null;

            if (request.Location != null)
            {
                var cleanProvince = request.Location.Province?.Trim() ?? "";
                var cleanDistrict = request.Location.District?.Replace(" İlçesi", "", StringComparison.OrdinalIgnoreCase).Replace(" İlçe", "", StringComparison.OrdinalIgnoreCase).Trim() ?? "";
                var cleanNeighborhood = request.Location.Neighborhood?.Replace(" Mahallesi", "", StringComparison.OrdinalIgnoreCase).Replace(" Mah.", "", StringComparison.OrdinalIgnoreCase).Replace(" Mh.", "", StringComparison.OrdinalIgnoreCase).Trim() ?? "";

                var province = await _db.provinces.FirstOrDefaultAsync(p => p.name.Contains(cleanProvince));
                if (province != null)
                {
                    provinceId = province.id;
                    var district = await _db.district.FirstOrDefaultAsync(d => d.province_id == provinceId && d.name.Contains(cleanDistrict));
                    if (district != null)
                    {
                        districtId = district.id ?? 0;
                        // HATA DÜZELTMESİ: EF Core'un çeviremediği .Equals(..., StringComparison) yerine ToLower() kullanıldı.
                        var neighborhood = await _db.neighborhoods.FirstOrDefaultAsync(n => 
                            n.district_id == districtId && 
                            n.name != null && n.name.ToLower() == cleanNeighborhood.ToLower());
                        if (neighborhood != null) neighborhoodId = neighborhood.id;
                    }
                }
            }
            
            // Eğer adres ID'si biliniyorsa doğrudan kullan, yoksa oluştur.
            int assignedAddressId = request.AddressId ?? 0;
            if (assignedAddressId == 0)
            {
                if (provinceId == 0) provinceId = 1; 
                if (districtId == 0) districtId = 1;
                if (neighborhoodId == 0) neighborhoodId = 1;

                var newAddress = new CustomerAddresses
                {
                    CustomerId = customer.Id,
                    ProvinceId = provinceId,
                    DistrictId = districtId,
                    NeighborhoodId = neighborhoodId,
                    AddressDetail = request.Location?.FullAddress ?? "Adres detayı girilmedi",
                    StreetName = finalStreetName,
                    AvenueName = finalAvenueName,
                    BuildingNo = request.BuildingNo,
                    FloorNo = request.FloorNo,
                    ApartmentNo = request.ApartmentNo,
                    Latitude = request.Location?.Lat,
                    Longitude = request.Location?.Lon,
                    Company = request.Company,
                    CustomerNote = request.CustomerNote,
                    AddressTitle = "Sipariş Adresi",
                    IsDefault = false, // Yeni adres varsayılan yapılmamalı
                    Status = true,
                    CreatedDate = DateTime.Now
                };
                _db.CustomerAddresses.Add(newAddress);
                await _db.SaveChangesAsync();
                assignedAddressId = newAddress.Id;
            }


            // 4. Fiyatları ve Ürünleri Sunucudan Çekme
            var now = DateTime.Now;
            var menuIds = request.Items.Select(i => i.MenuId).Distinct().ToList();
            var optionIds = request.Items.SelectMany(i => i.SelectedOptions ?? new List<int>()).Distinct().ToList();

            var menusFromDb = await _db.Menus
                .Include(m => m.Prices)
                .Where(m => menuIds.Contains(m.Id) && m.IsActive && !m.Deleted)
                .ToDictionaryAsync(m => m.Id, m => m);

            var optionsFromDb = await _db.MenuOptions
                .Where(o => optionIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o);

            decimal calculatedTotalPrice = 0;
            var orderItemsToAdd = new List<OrderItems>();

            // 5. Sipariş Kalemlerini ve Fiyatları Sunucu Tarafında Hesaplama
            foreach (var item in request.Items)
            {
                if (!menusFromDb.TryGetValue(item.MenuId, out var dbMenu))
                {
                    throw new Exception($"Geçersiz ürün (ID: {item.MenuId}) tespit edildi.");
                }

                var basePriceRecord = dbMenu.Prices.FirstOrDefault();
                decimal basePrice = basePriceRecord?.Price ?? 0;

                decimal optionsPrice = 0;
                var orderItemOptionsToAdd = new List<OrderItemOption>();

                if (item.SelectedOptions != null)
                {
                    foreach (var optionId in item.SelectedOptions)
                    {
                        if (!optionsFromDb.TryGetValue(optionId, out var dbOption))
                        {
                            throw new Exception($"Geçersiz seçenek (ID: {optionId}) tespit edildi.");
                        }
                        optionsPrice += dbOption.PriceAdjustment;
                        orderItemOptionsToAdd.Add(new OrderItemOption
                        {
                            MenuOptionId = dbOption.Id,
                            OptionName = dbOption.OptionName,
                            PriceAdjustment = dbOption.PriceAdjustment
                        });
                    }
                }

                decimal singleItemPrice = basePrice + optionsPrice;
                calculatedTotalPrice += singleItemPrice * item.Quantity;

                orderItemsToAdd.Add(new OrderItems
                {
                    MenuId = item.MenuId,
                    Quantity = item.Quantity,
                    Price = basePrice, // Sadece ana ürünün taban fiyatını kaydet
                    
                    // Notes = item.Note, // HATA: Bu alan veritabanında bulunmuyor. Sipariş notu genel olarak tutuluyor.
                    OrderItemOptions = orderItemOptionsToAdd
                });
            }

            // 6. Güvenlik ve Komisyon Kontrolleri
            var serviceArea = await _db.RestaurantNeighborhoods
                .FirstOrDefaultAsync(rn => rn.RestaurantId == request.RestaurantId && rn.NeighborhoodId == neighborhoodId && rn.IsActive);

            if (serviceArea == null)
            {
                return Json(new { success = false, message = "Restoran seçili teslimat adresine hizmet vermemektedir." });
            }

            if (calculatedTotalPrice < serviceArea.MinBasketAmount)
            {
                return Json(new { success = false, message = $"Sipariş tutarınız ({calculatedTotalPrice:N2} TL), minimum sepet tutarının ({serviceArea.MinBasketAmount:N2} TL) altındadır." });
            }
            
            decimal commissionAmount = 0;
            var activeCommission = await _db.Commissions.FirstOrDefaultAsync(c => c.StartDate <= now && c.EndDate >= now);
            if (activeCommission != null) commissionAmount = activeCommission.CommissionAmount;

            // 7. Siparişi (Orders) Veritabanına Yazma
            
            // Müşteri notunu birleştirme
            string? addressNote = null;
            if (assignedAddressId > 0)
            {
                var address = await _db.CustomerAddresses.FindAsync(assignedAddressId);
                addressNote = address?.CustomerNote;
            }

            var combinedNote = new List<string?> { addressNote, request.CustomerNote }
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToList();
            var finalCustomerNote = combinedNote.Any() ? string.Join(" - ", combinedNote) : null;

            int paymentMethodId = request.PaymentMethod switch { "online" => 1, "card_at_door" => 2, "cash" => 3, _ => 3 };

            var order = new Orders
            {
                CustomerId = customer.Id,
                CustomerAddressId = assignedAddressId,
                RestaurantId = request.RestaurantId,
                PaymentMethodId = paymentMethodId,
                OrderStatusId = 1, // 1: Sipariş Alındı
                TotalPrice = calculatedTotalPrice,
                Status = "1", // Aktif
                CustomerNote = finalCustomerNote, // Birleştirilmiş notu kullan
                CommissionAmount = commissionAmount,
                CreatedDate = now,
                OrderItems = orderItemsToAdd
            };

            _db.Orders.Add(order);
            
            // 8. Durum Geçmişini Ekleme
            _db.OrderHistoryStatus.Add(new OrderHistoryStatus { Order = order, Status = 1, Date = now });

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            
            // Session Güncelleme
            HttpContext.Session.SetInt32("CustomerId", customer.Id);
            HttpContext.Session.SetString("CustomerName", customer.FullName?.Split(' ').FirstOrDefault() ?? "");
            HttpContext.Session.SetString("IsNewUser", "false");

            return Json(new { success = true, message = "Siparişiniz başarıyla alındı." });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            var detailMsg = ex.InnerException?.Message ?? ex.Message;
            // Loglama mekanizması eklenebilir.
            return Json(new { success = false, message = "Sipariş işlemi sırasında bir hata oluştu: " + ex.Message, detail = detailMsg });
        }
    }

    [HttpGet]
    public async Task<IActionResult> MyAccount()
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var customer = await _db.Customers
            .FirstOrDefaultAsync(c => c.Id == customerId.Value && c.Status);
        
        if (customer == null)
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }

        return View(customer);
    }

    [HttpPost]
    public async Task<JsonResult> SaveContactInfo(string firstName, string lastName, string mobileNumber, DateTime? birthdate)
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return Json(new { success = false, message = "Lütfen önce giriş yapın." });
        }

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == customerId.Value && c.Status);
        if (customer == null)
        {
            return Json(new { success = false, message = "Müşteri bulunamadı." });
        }

        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
        {
            return Json(new { success = false, message = "Ad ve soyad boş bırakılamaz." });
        }
        if (firstName.Trim().Equals("Yeni", StringComparison.OrdinalIgnoreCase) && lastName.Trim().Equals("Üye", StringComparison.OrdinalIgnoreCase))
        {
            return Json(new { success = false, message = "Lütfen geçerli bir ad ve soyad girin." });
        }

        customer.FullName = (firstName.Trim() + " " + lastName.Trim());
        customer.MobilePhone = mobileNumber?.Trim() ?? "";
        customer.Birthdate = birthdate;

        await _db.SaveChangesAsync();

        HttpContext.Session.SetString("CustomerName", firstName.Trim());
        HttpContext.Session.SetString("IsNewUser", "false");

        return Json(new { success = true, message = "Kişisel bilgileriniz başarıyla güncellendi." });
    }

    [HttpPost]
    public async Task<JsonResult> SaveEmail(string email)
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return Json(new { success = false, message = "Lütfen önce giriş yapın." });
        }

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == customerId.Value && c.Status);
        if (customer == null)
        {
            return Json(new { success = false, message = "Müşteri bulunamadı." });
        }

        customer.Email = email?.Trim();
        await _db.SaveChangesAsync();

        return Json(new { success = true, message = "E-posta adresiniz başarıyla güncellendi." });
    }

    [HttpPost]
    public async Task<JsonResult> SavePassword(string currentPassword, string newPassword)
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return Json(new { success = false, message = "Lütfen önce giriş yapın." });
        }

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == customerId.Value && c.Status);
        if (customer == null)
        {
            return Json(new { success = false, message = "Müşteri bulunamadı." });
        }

        // Eğer mevcut bir şifre varsa ve uyuşmuyorsa hata ver
        if (!string.IsNullOrEmpty(customer.Password) && customer.Password != currentPassword)
        {
            return Json(new { success = false, message = "Mevcut şifreniz hatalı." });
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            return Json(new { success = false, message = "Yeni şifre en az 6 karakter olmalıdır." });
        }

        customer.Password = newPassword;
        await _db.SaveChangesAsync();

        return Json(new { success = true, message = "Şifreniz başarıyla güncellendi." });
    }

    [HttpPost]
    public async Task<JsonResult> SaveCampaignPreferences(bool emailConsent, bool smsConsent)
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return Json(new { success = false, message = "Lütfen önce giriş yapın." });
        }

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == customerId.Value && c.Status);
        if (customer == null)
        {
            return Json(new { success = false, message = "Müşteri bulunamadı." });
        }

        customer.CampaignEmailOptIn = emailConsent;
        customer.CampaignSmsOptIn = smsConsent;
        await _db.SaveChangesAsync();

        return Json(new { success = true, message = "Kampanya tercihleriniz başarıyla güncellendi." });
    }

    [HttpPost]
    public async Task<JsonResult> DeleteAccount()
    {
        var customerId = HttpContext.Session.GetInt32("CustomerId");
        if (customerId == null)
        {
            return Json(new { success = false, message = "Lütfen önce giriş yapın." });
        }

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == customerId.Value && c.Status);
        if (customer == null)
        {
            return Json(new { success = false, message = "Müşteri bulunamadı." });
        }

        customer.Status = false; // Hesabı pasife al
        await _db.SaveChangesAsync();

        HttpContext.Session.Clear(); // Oturumu sonlandır

        return Json(new { success = true, message = "Hesabınız başarıyla silindi." });
    }
}