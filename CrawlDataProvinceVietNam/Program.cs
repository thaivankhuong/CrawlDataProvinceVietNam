// See https://aka.ms/new-console-template for more information

using CrawlDataProvinceVietNam.Helper;
using CrawlDataProvinceVietNam.Model;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;
using NetTopologySuite.Index.HPRtree;
using NetTopologySuite.IO;
using Npgsql;
using System;
using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;

//await CrawlDatFromSatNhapDanSo();
//await CopyDataFromCrawlToLotusDatabase();
async Task  CrawlDatFromSatNhapDanSo()
{
    var jsonPath = Path.Combine(AppContext.BaseDirectory, "DataJson", "dsTinh.json");
    var json = await File.ReadAllTextAsync(jsonPath);

    var options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };

    var rawList = JsonSerializer.Deserialize<List<ProvinceRaw>>(json, options);
    //rawList = rawList.Where(s => s.mahc == 8 || s.mahc == 3).ToList();
    var provinces = rawList.Select(ConvertHelper.Convert).ToList();

    var optionsFeatureMap = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };

    var jsonPathTinh34 = Path.Combine(AppContext.BaseDirectory, "DataJson", "tinh34.json");
    var jsonString = await File.ReadAllTextAsync(jsonPathTinh34);
    var dataFeatureCollection = JsonSerializer.Deserialize<List<CrawlDataProvinceVietNam.Model.FeatureCollection>>(jsonString, optionsFeatureMap);
    var provinceFromDataBase = await GetAllProvincesAsync();

    
    int numberProvinceSave = 0;
    int numberCommunesSave = 0;
    foreach (var p in provinces)
    {
        var existProvince = provinceFromDataBase.FirstOrDefault(pr =>
            pr.Id == p.Id ||
            pr.AdminCode == p.Mahc
        );

        if (existProvince == null)
        {
            var featureCollection = dataFeatureCollection.FirstOrDefault(fc =>
                                        fc.Features != null &&
                                        fc.Features.Count > 0 &&
                                        fc.Features[0].Properties.Matinh == p.Mahc.ToString()
                                    );
            p.MaTinh34XX = featureCollection?.Features?.FirstOrDefault()?.Id;

            var province = ConvertHelper.ConvertToCleanModel(p);
            province.Province34Id = Convert.ToString(p.MaTinh34XX);
            province.ProvinceCode = featureCollection?.Features?.FirstOrDefault()?.Properties.Matinh;
            // Gọi API theo mahc
            var result = await CallBandoApiAsync(p.Mahc);
            var resultPreadJson = await CallPreadJsonAsync(p.MaTinh34XX);

            if (!string.IsNullOrEmpty(resultPreadJson))
            {
                var optionsProvincePreadJson = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                var geoData = JsonSerializer.Deserialize<RootFeatureCollection>(resultPreadJson, optionsProvincePreadJson);
                if (geoData != null)
                {
                    var provinceGeometry = ConvertHelper.ConvertProvinceGeometry(geoData);
                    province.Geometry = provinceGeometry;
                    province.Bbox = geoData.Bbox;
                    // insert province to database
                    await InsertProvinceAsync(province);
                    numberProvinceSave++;
                    Console.WriteLine($"🎉 DONE! Saved Province → {province.Name} {numberProvinceSave}");

                }
            }
        }
        else
        {
            // Update again Geometry 

            var featureCollection = dataFeatureCollection.FirstOrDefault(fc =>
                                        fc.Features != null &&
                                        fc.Features.Count > 0 &&
                                        fc.Features[0].Properties.Matinh == p.Mahc.ToString()
                                    );
            p.MaTinh34XX = featureCollection?.Features?.FirstOrDefault()?.Id;

            var province = ConvertHelper.ConvertToCleanModel(p);
            province.Province34Id = Convert.ToString(p.MaTinh34XX);
            province.ProvinceCode = featureCollection?.Features?.FirstOrDefault()?.Properties.Matinh;
            // Gọi API theo mahc
            var result = await CallBandoApiAsync(p.Mahc);
            var resultPreadJson = await CallPreadJsonAsync(p.MaTinh34XX);

            if (!string.IsNullOrEmpty(resultPreadJson))
            {
                var optionsProvincePreadJson = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                var geoData = JsonSerializer.Deserialize<RootFeatureCollection>(resultPreadJson, optionsProvincePreadJson);
                if (geoData != null)
                {
                    var provinceGeometry = ConvertHelper.ConvertProvinceGeometry(geoData);
                    await UpdateBboxGeometryAsync(p.Id, geoData.Bbox.ToArray(), provinceGeometry);
                }
            }

        }
        continue;
        var resultMahc = await CallBandoApiAsync(p.Mahc);
        var listUnits = ParseBandoApiResult(resultMahc);
        var listCommunesInProvince = await GetCommunesByProvinceIdAsync(p.Id);
        foreach (var xa in listUnits)
        {
            if (listCommunesInProvince.Any(c =>
                c.CommuneId == xa.Id ||
                c.CommuneCode == xa.Ma ||
                c.Commune3321Id == xa.Maxa.ToString() ||
                c.CommuneInternalId == xa.Tenhc
            ))
            {
                Console.WriteLine($"🎉 DONE! Xa TON TAI → {xa.Tentinh} {numberCommunesSave}");

                continue; // xã đã tồn tại
            }
            else
            {
                var item = await ProcessXaAsync(p, xa);
                if (item != null)
                {
                    await InsertCommuneAsync(item);
                }
                numberCommunesSave++;
                Console.WriteLine($"🎉 DONE! Đã lưu xã → {item.NameNew} {numberCommunesSave}");
            }
            await Task.Delay(180); // tránh spam server
        }
    }
}


async Task<Communes?> ProcessXaAsync(Province p, HcUnit xa)
{
    // 1) Lấy info WMS (để lấy Commune3321Id)
    var jsonXaInfo = await GetXaInfo(xa);
    if (string.IsNullOrWhiteSpace(jsonXaInfo))
        return null;

    var wmsInfo = JsonSerializer.Deserialize<JsonElement>(jsonXaInfo);
    string xaId = wmsInfo
                    .GetProperty("features")[0]
                    .GetProperty("id")
                    .GetString();                  // vd: xa3321.1814

    // 2) Lấy geometry xã
    var geometryJson = await CallXaGeometryAsync(xaId);
    if (string.IsNullOrWhiteSpace(geometryJson))
    {
        Console.WriteLine($"⚠️ Không lấy geometry xã: {xa.Tenhc}");
        return null;
    }

    var (geom, bbox) = GeoHelper.ConvertXaGeometryFromJson(geometryJson);
    if (geom != null && bbox != null)
    {
        Console.WriteLine($"✔ {xa.Tenhc} → OK");

        // 3) Build Communes object
        var commune = new Communes
        {
            CommuneId = xa.Id,               // id của xã (API ptracuu)
            ProvinceId = p.Id,               // id tỉnh FK
            CommuneCode = xa.Ma,                        // ma: "0665"
            Commune3321Id = xaId,                       // xa3321.xxxx
            CommuneInternalId = xa.Maxa.ToString(),     // maxa nội bộ QGIS
            Name = xa.Tenhc,
            NameNew = xa.Khoa,
            Type = xa.Loai,
            AreaKm2 = xa.DientichKm2,
            Population = long.TryParse(xa.DansoNguoi, out var pop) ? pop : null,
            Longitude = xa.KinhDo,
            Latitude = xa.ViDo,
            BeforeMerger = xa.TruocSapNhap,
            Geometry = geom,
            Bbox = bbox,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        return commune;
    }
    else
    {
        Console.WriteLine($"⚠️ Không chuyển geometry xã: {xa.Tenhc}");
        return null;
    }
}


async Task<string?> GetXaInfo(HcUnit xa)
{
    // 1. Convert to EPSG3857
    var (x, y) = Wgs84To3857(xa.KinhDo, xa.ViDo);

    // 2. Create BBOX
    double size = 500; // 500m radius tile
    double minx = x - size;
    double miny = y - size;
    double maxx = x + size;
    double maxy = y + size;

    // 3. Build WMS URL
    string url =
        "https://email.bando.com.vn/cgi-bin/qgis_mapserv.fcgi.exe"
        + "?SERVICE=WMS"
        + "&VERSION=1.3.0"
        + "&REQUEST=GetFeatureInfo"
        + "&QUERY_LAYERS=xa3321"
        + "&LAYERS=xa3321"
        + "&INFO_FORMAT=application/json"
        + "&FORMAT=image/png"
        + "&WIDTH=256&HEIGHT=256"
        + "&I=128&J=128"
        + "&CRS=EPSG:3857"
        + $"&BBOX={minx},{miny},{maxx},{maxy}"
        + "&MAP=d:/qgisserver/bando34tinh/bd34tinh4.qgz";

    // 4. Send
    using var client = new HttpClient();
    var resp = await client.GetAsync(url);
    if (!resp.IsSuccessStatusCode)
        return null;

    return await resp.Content.ReadAsStringAsync();
}


async Task<string> CallBandoApiAsync(int mahc)
{
    using var handler = new HttpClientHandler
    {
        UseCookies = false // QUAN TRỌNG để tự set cookie PHPSESSID
    };

    using var client = new HttpClient(handler);

    var request = new HttpRequestMessage(HttpMethod.Post, "https://sapnhap.bando.com.vn/ptracuu");

    // Headers y chang curl
    request.Headers.Add("Accept", "text/plain, */*; q=0.01");
    request.Headers.Add("Accept-Language", "vi,en-US;q=0.9,en;q=0.8");
    request.Headers.Add("Origin", "https://sapnhap.bando.com.vn");
    request.Headers.Add("Referer", "https://sapnhap.bando.com.vn/");
    request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Safari/537.36");
    request.Headers.Add("sec-ch-ua", "\"Chromium\";v=\"142\", \"Google Chrome\";v=\"142\", \"Not_A Brand\";v=\"99\"");
    request.Headers.Add("sec-ch-ua-mobile", "?0");
    request.Headers.Add("sec-ch-ua-platform", "\"Windows\"");
    request.Headers.Add("Connection", "keep-alive");

    // Cookie PHPSESSID → phải lấy từ trình duyệt
    request.Headers.Add("Cookie", "PHPSESSID=1f3adcdmbpvqi67bs3h83s5nfh");

    // Dữ liệu POST (application/x-www-form-urlencoded)
    var data = new Dictionary<string, string>
    {
        ["id"] = mahc.ToString()
    };

    request.Content = new FormUrlEncodedContent(data);

    // Gửi request
    var response = await client.SendAsync(request);

    response.EnsureSuccessStatusCode();

    return await response.Content.ReadAsStringAsync();
}

async Task<string> CallPreadJsonAsync(string tinhId34)
{
    using var handler = new HttpClientHandler
    {
        UseCookies = false // để tự set cookie PHPSESSID
    };

    using var client = new HttpClient(handler);

    var request = new HttpRequestMessage(HttpMethod.Post, "https://sapnhap.bando.com.vn/pread_json");

    // Headers theo curl
    request.Headers.Add("Accept", "text/plain, */*;q=0.01");
    request.Headers.Add("Accept-Language", "vi,en-US;q=0.9,en;q=0.8");
    request.Headers.Add("Origin", "https://sapnhap.bando.com.vn");
    request.Headers.Add("Referer", "https://sapnhap.bando.com.vn/");
    request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Safari/537.36");
    request.Headers.Add("sec-ch-ua", "\"Chromium\";v=\"142\", \"Google Chrome\";v=\"142\", \"Not_A Brand\";v=\"99\"");
    request.Headers.Add("sec-ch-ua-mobile", "?0");
    request.Headers.Add("sec-ch-ua-platform", "\"Windows\"");
    request.Headers.Add("Connection", "keep-alive");

    // Cookie PHPSESSID — lấy từ browser
    request.Headers.Add("Cookie", "PHPSESSID=1f3adcdmbpvqi67bs3h83s5nfh");

    // Form body: id = tinh34.xx
    var data = new Dictionary<string, string>
    {
        ["id"] = tinhId34
    };

    request.Content = new FormUrlEncodedContent(data);

    // Send
    var response = await client.SendAsync(request);
    response.EnsureSuccessStatusCode();

    var content = await response.Content.ReadAsStringAsync();
    return content;
}

static List<HcUnit> ParseBandoApiResult(string json)
{
    var options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };

    var rawList = JsonSerializer.Deserialize<List<HcUnitRaw>>(json, options);

    return rawList.Select(ConvertHelper.ConvertHcUnit).ToList();
}


#region HANOI
async Task<List<string>> ScanCommunesSafe(RootFeatureCollection hanoiGeometry)
{
    var bbox = hanoiGeometry.Bbox;

    var (minX, minY) = Wgs84To3857(bbox[0], bbox[1]);
    var (maxX, maxY) = Wgs84To3857(bbox[2], bbox[3]);

    var communes = new HashSet<string>();

    int tilesX = 20;
    int tilesY = 20;

    double dx = (maxX - minX) / tilesX;
    double dy = (maxY - minY) / tilesY;

    for (int ix = 0; ix < tilesX; ix++)
    {
        for (int iy = 0; iy < tilesY; iy++)
        {
            double x1 = minX + ix * dx;
            double y1 = minY + iy * dy;
            double x2 = x1 + dx;
            double y2 = y1 + dy;

            var json = await CallWmsGetFeatureInfoSafe(x1, y1, x2, y2);

            if (json == null)
                continue;

            var match = Regex.Match(json, "\"layer\"\\s*:\\s*\"(xa[0-9]+)\"");
            if (match.Success)
            {
                string layer = match.Groups[1].Value;
                communes.Add(layer);

                Console.WriteLine($"✔ Tìm thấy xã: {layer}");
            }
            else
            {
                Console.WriteLine($"✔ Không Tìm thấy xã: ix:{ix} iy:{iy}");

            }
        }
    }

    return communes.ToList();
}

async Task<string?> CallWmsGetFeatureInfoSafe(
    double minx, double miny,
    double maxx, double maxy)
{
    try
    {
        string url =
            "https://email.bando.com.vn/cgi-bin/qgis_mapserv.fcgi.exe"
            + "?SERVICE=WMS"
            + "&VERSION=1.3.0"
            + "&REQUEST=GetFeatureInfo"
            + "&QUERY_LAYERS=xa3321"
            + "&LAYERS=xa3321"
            + "&FORMAT=image/png"
            + "&INFO_FORMAT=application/json"
            + "&FEATURE_COUNT=10"
            + "&WIDTH=256&HEIGHT=256"
            + "&I=128&J=128"
            + "&CRS=EPSG:3857"
            + $"&BBOX={minx},{miny},{maxx},{maxy}"
            + "&MAP=d:/qgisserver/bando34tinh/bd34tinh4.qgz";

        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("User-Agent", "Mozilla/5.0");
        request.Headers.Add("Accept", "*/*");
        request.Headers.Add("Origin", "https://sapnhap.bando.com.vn");

        HttpClient _client = new HttpClient(new HttpClientHandler
                   {
                       UseCookies = false
                   })
        {
            Timeout = TimeSpan.FromSeconds(10) // tránh treo request
        };

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync();
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"⚠️ Lỗi WMS tile: {ex.Message}");
        Console.ResetColor();

        return null;      // vẫn tiếp tục vòng lặp
    }
}

static (double x, double y) Wgs84To3857(double lon, double lat)
{
    double x = lon * 20037508.34 / 180;
    double y = Math.Log(Math.Tan((90 + lat) * Math.PI / 360)) / (Math.PI / 180);
    y = y * 20037508.34 / 180;
    return (x, y);
}

#endregion

async Task<string?> CallXaGeometryAsync(string xaId)
{
    using var handler = new HttpClientHandler
    {
        UseCookies = false
    };

    using var client = new HttpClient(handler);

    var request = new HttpRequestMessage(HttpMethod.Post,
        "https://sapnhap.bando.com.vn/pread_json");

    request.Headers.Add("Accept", "text/plain, */*; q=0.01");
    request.Headers.Add("Accept-Language", "vi,en-US;q=0.9,en;q=0.8");
    request.Headers.Add("Origin", "https://sapnhap.bando.com.vn");
    request.Headers.Add("Referer", "https://sapnhap.bando.com.vn/");
    request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/142.0.0.0 Safari/537.36");
    request.Headers.Add("sec-ch-ua", "\"Chromium\";v=\"142\", \"Google Chrome\";v=\"142\", \"Not_A Brand\";v=\"99\"");
    request.Headers.Add("sec-ch-ua-mobile", "?0");
    request.Headers.Add("sec-ch-ua-platform", "\"Windows\"");
    request.Headers.Add("Connection", "keep-alive");

    // cookie PHPSESSID của bạn
    request.Headers.Add("Cookie", "PHPSESSID=1f3adcdmbpvqi67bs3h83s5nfh");

    var form = new Dictionary<string, string>
    {
        ["id"] = xaId
    };

    request.Content = new FormUrlEncodedContent(form);

    var resp = await client.SendAsync(request);
    if (!resp.IsSuccessStatusCode)
        return null;

    return await resp.Content.ReadAsStringAsync();
}

#region Query - SAVE DATA TO PORSTGRESQL 
async Task<List<Provinces>> GetAllProvincesAsync()
{
    var provinces = new List<Provinces>();

    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        SELECT 
            id,
            admin_code,
            name,
            area_km2,
            population,
            administrative_center,
            longitude,
            latitude,
            before_merger,
            administrative_units_info,
            province34_id,
            province_code,
            geometry
        FROM provinces
        ORDER BY id;
    ";

    await using var reader = await cmd.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        var p = new Provinces
        {
            Id = reader.GetInt32(0),
            AdminCode = reader.GetInt32(1),
            Name = reader.GetString(2),
            AreaKm2 = reader.GetDouble(3),
            Population = reader.GetInt64(4),
            AdministrativeCenter = reader.GetString(5),
            Longitude = reader.GetDouble(6),
            Latitude = reader.GetDouble(7),
            BeforeMerger = reader.GetString(8),
            AdministrativeUnitsInfo = reader.GetString(9),
            Province34Id = reader.GetString(10),
            ProvinceCode = reader.GetString(11),
            Geometry = !reader.IsDBNull(12)
                ? (NetTopologySuite.Geometries.MultiPolygon)reader[12]
                : null
        };

        provinces.Add(p);
    }

    return provinces;
}

async Task<bool> ProvinceExistsAsync(
    int id,
    int adminCode,
    string province34Id,
    string provinceCode)
{
    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        SELECT 1
        FROM provinces
        WHERE id = @id
           OR admin_code = @adminCode
           OR province34_id = @province34Id
           OR province_code = @provinceCode
        LIMIT 1;
    ";

    cmd.Parameters.AddWithValue("@id", id);
    cmd.Parameters.AddWithValue("@adminCode", adminCode);
    cmd.Parameters.AddWithValue("@province34Id", province34Id ?? "");
    cmd.Parameters.AddWithValue("@provinceCode", provinceCode ?? "");

    var result = await cmd.ExecuteScalarAsync();

    return result != null;
}

async Task<bool> CommuneExistsAsync(
    string communeId,
    string communeCode,
    string commune3321Id,
    string communeInternalId)
{
    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        SELECT 1
        FROM communes
        WHERE commune_id = @communeId
           OR commune_code = @communeCode
           OR commune3321_id = @commune3321Id
           OR commune_internal_id = @communeInternalId
        LIMIT 1;
    ";

    cmd.Parameters.AddWithValue("@communeId", communeId ?? "");
    cmd.Parameters.AddWithValue("@communeCode", communeCode ?? "");
    cmd.Parameters.AddWithValue("@commune3321Id", commune3321Id ?? "");
    cmd.Parameters.AddWithValue("@communeInternalId", communeInternalId ?? "");

    var result = await cmd.ExecuteScalarAsync();
    return result != null;
}

async Task InsertProvinceAsync(Provinces p)
{
    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        INSERT INTO provinces
        (
            id, admin_code, name, area_km2, population,
            administrative_center, longitude, latitude,
            before_merger, administrative_units_info,
            province34_id, province_code, bbox, geometry
        )
        VALUES
        (
            @id, @adminCode, @name, @area, @pop,
            @center, @lng, @lat,
            @before, @adminUnits,
            @p34, @pcode, @bbox, @geo
        )
        ON CONFLICT (id) DO UPDATE SET
            admin_code = EXCLUDED.admin_code,
            name = EXCLUDED.name,
            area_km2 = EXCLUDED.area_km2,
            population = EXCLUDED.population,
            administrative_center = EXCLUDED.administrative_center,
            longitude = EXCLUDED.longitude,
            latitude = EXCLUDED.latitude,
            before_merger = EXCLUDED.before_merger,
            administrative_units_info = EXCLUDED.administrative_units_info,
            province34_id = EXCLUDED.province34_id,
            province_code = EXCLUDED.province_code,
            bbox = EXCLUDED.bbox,
            geometry = EXCLUDED.geometry;
    ";

    cmd.Parameters.AddWithValue("@id", p.Id);
    cmd.Parameters.AddWithValue("@adminCode", p.AdminCode);
    cmd.Parameters.AddWithValue("@name", p.Name);
    cmd.Parameters.AddWithValue("@area", p.AreaKm2);
    cmd.Parameters.AddWithValue("@pop", p.Population);
    cmd.Parameters.AddWithValue("@center", p.AdministrativeCenter);
    cmd.Parameters.AddWithValue("@lng", p.Longitude);
    cmd.Parameters.AddWithValue("@lat", p.Latitude);
    cmd.Parameters.AddWithValue("@before", p.BeforeMerger);
    cmd.Parameters.AddWithValue("@adminUnits", p.AdministrativeUnitsInfo);
    cmd.Parameters.AddWithValue("@p34", p.Province34Id);
    cmd.Parameters.AddWithValue("@pcode", p.ProvinceCode);

    // bbox → double[]
    if (p.Bbox != null)
        cmd.Parameters.AddWithValue("@bbox", p.Bbox.ToArray());
    else
        cmd.Parameters.AddWithValue("@bbox", DBNull.Value);

    // geometry
    if (p.Geometry != null)
        cmd.Parameters.AddWithValue("@geo", p.Geometry);
    else
        cmd.Parameters.AddWithValue("@geo", DBNull.Value);

    await cmd.ExecuteNonQueryAsync();
}

async Task InsertCommuneAsync(Communes c)
{
    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        INSERT INTO communes
        (
            commune_id, province_id, commune_code, commune3321_id,
            commune_internal_id, name, name_new, type,
            area_km2, population, longitude, latitude,
            before_merger, bbox, geometry, created_at, updated_at
        )
        VALUES
        (
            @id, @provinceId, @code, @c3321,
            @internal, @name, @nameNew, @type,
            @area, @pop, @lng, @lat,
            @before, @bbox, @geo, NOW(), NOW()
        )
        ON CONFLICT (commune_id) DO UPDATE SET
            province_id = EXCLUDED.province_id,
            commune_code = EXCLUDED.commune_code,
            commune3321_id = EXCLUDED.commune3321_id,
            commune_internal_id = EXCLUDED.commune_internal_id,
            name = EXCLUDED.name,
            name_new = EXCLUDED.name_new,
            type = EXCLUDED.type,
            area_km2 = EXCLUDED.area_km2,
            population = EXCLUDED.population,
            longitude = EXCLUDED.longitude,
            latitude = EXCLUDED.latitude,
            before_merger = EXCLUDED.before_merger,
            bbox = EXCLUDED.bbox,
            geometry = EXCLUDED.geometry,
            updated_at = NOW();
    ";

    cmd.Parameters.AddWithValue("@id", c.CommuneId);
    cmd.Parameters.AddWithValue("@provinceId", c.ProvinceId);
    cmd.Parameters.AddWithValue("@code", c.CommuneCode);
    cmd.Parameters.AddWithValue("@c3321", c.Commune3321Id);
    cmd.Parameters.AddWithValue("@internal", c.CommuneInternalId);

    cmd.Parameters.AddWithValue("@name", c.Name);
    cmd.Parameters.AddWithValue("@nameNew", (object?)c.NameNew ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@type", (object?)c.Type ?? DBNull.Value);

    cmd.Parameters.AddWithValue("@area", (object?)c.AreaKm2 ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@pop", (object?)c.Population ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@lng", (object?)c.Longitude ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@lat", (object?)c.Latitude ?? DBNull.Value);

    cmd.Parameters.AddWithValue("@before", (object?)c.BeforeMerger ?? DBNull.Value);

    // bbox → double[]
    if (c.Bbox != null)
        cmd.Parameters.AddWithValue("@bbox", c.Bbox.ToArray());
    else
        cmd.Parameters.AddWithValue("@bbox", DBNull.Value);

    // geometry
    if (c.Geometry != null)
        cmd.Parameters.AddWithValue("@geo", c.Geometry);
    else
        cmd.Parameters.AddWithValue("@geo", DBNull.Value);

    await cmd.ExecuteNonQueryAsync();
}

async Task UpdateBboxGeometryAsync(long provinceId, double[]? bbox, object? geometry)
{
    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        UPDATE provinces
        SET
            bbox = @bbox,
            geometry = @geo
        WHERE id = @id;
    ";

    cmd.Parameters.AddWithValue("@id", provinceId);

    // bbox → double[]
    if (bbox != null)
        cmd.Parameters.AddWithValue("@bbox", bbox.ToArray());
    else
        cmd.Parameters.AddWithValue("@bbox", DBNull.Value);

    // geometry → json / string / bytea (tùy kiểu bạn đang lưu)
    if (geometry != null)
        cmd.Parameters.AddWithValue("@geo", geometry);
    else
        cmd.Parameters.AddWithValue("@geo", DBNull.Value);

    await cmd.ExecuteNonQueryAsync();
}

async Task<List<Communes>> GetCommunesByProvinceIdAsync(int provinceId)
{
    var communes = new List<Communes>();

    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        SELECT 
            commune_id,
            province_id,
            commune_code,
            commune3321_id,
            commune_internal_id,
            name,
            name_new,
            type,
            area_km2,
            population,
            longitude,
            latitude,
            before_merger,
            bbox,
            geometry,
            created_at,
            updated_at
        FROM communes
        WHERE province_id = @pid
        ORDER BY commune_code;
    ";

    cmd.Parameters.AddWithValue("@pid", provinceId);

    await using var reader = await cmd.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        var c = new Communes
        {
            CommuneId = reader.GetInt32(0),
            ProvinceId = reader.GetInt32(1),
            CommuneCode = reader.GetString(2),
            Commune3321Id = reader.GetString(3),
            CommuneInternalId = reader.GetString(4),
            Name = reader.GetString(5),
            NameNew = reader.IsDBNull(6) ? null : reader.GetString(6),
            Type = reader.IsDBNull(7) ? null : reader.GetString(7),
            AreaKm2 = reader.IsDBNull(8) ? null : reader.GetDouble(8),
            Population = reader.IsDBNull(9) ? null : reader.GetInt64(9),
            Longitude = reader.IsDBNull(10) ? null : reader.GetDouble(10),
            Latitude = reader.IsDBNull(11) ? null : reader.GetDouble(11),
            BeforeMerger = reader.IsDBNull(12) ? null : reader.GetString(12),

            // bbox: double precision[]
            Bbox = reader.IsDBNull(13)
                    ? new List<double>()
                    : ((double[])reader[13]).ToList(),

            // geometry
            Geometry = reader.IsDBNull(14)
                    ? null
                    : (MultiPolygon)reader[14],

            CreatedAt = reader.IsDBNull(15) ? null : reader.GetDateTime(15),
            UpdatedAt = reader.IsDBNull(16) ? null : reader.GetDateTime(16)
        };

        communes.Add(c);
    }

    return communes;
}

async Task<List<Communes>> GetAllCommunesAsync()
{
    var communes = new List<Communes>();

    await using var conn = await PgHelper.GetConn();
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        SELECT 
            commune_id,
            province_id,
            commune_code,
            commune3321_id,
            commune_internal_id,
            name,
            name_new,
            type,
            area_km2,
            population,
            longitude,
            latitude,
            before_merger,
            bbox,
            geometry,
            created_at,
            updated_at
        FROM communes
        ORDER BY commune_id;
    ";
    await using var reader = await cmd.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        var c = new Communes
        {
            CommuneId = reader.GetInt32(0),
            ProvinceId = reader.GetInt32(1),
            CommuneCode = reader.GetString(2),
            Commune3321Id = reader.GetString(3),
            CommuneInternalId = reader.GetString(4),
            Name = reader.GetString(5),
            NameNew = reader.IsDBNull(6) ? null : reader.GetString(6),
            Type = reader.IsDBNull(7) ? null : reader.GetString(7),
            AreaKm2 = reader.IsDBNull(8) ? null : reader.GetDouble(8),
            Population = reader.IsDBNull(9) ? null : reader.GetInt64(9),
            Longitude = reader.IsDBNull(10) ? null : reader.GetDouble(10),
            Latitude = reader.IsDBNull(11) ? null : reader.GetDouble(11),
            BeforeMerger = reader.IsDBNull(12) ? null : reader.GetString(12),

            // bbox: double precision[]
            Bbox = reader.IsDBNull(13)
                    ? new List<double>()
                    : ((double[])reader[13]).ToList(),

            // geometry
            Geometry = reader.IsDBNull(14)
                    ? null
                    : (MultiPolygon)reader[14],

            CreatedAt = reader.IsDBNull(15) ? null : reader.GetDateTime(15),
            UpdatedAt = reader.IsDBNull(16) ? null : reader.GetDateTime(16)
        };

        communes.Add(c);
    }

    return communes;
}
#endregion

#region Move Database 

async Task CopyDataFromCrawlToLotusDatabase()
{
    // Open source DB (crawl)
    await using var crawlConn = await PgHelper.GetConn();

    // Open target DB (Lotus)
    await using var lotusConn = await PgHelper.GetConn(true);

    var allProvinces = await GetAllProvincesAsync();
    var allCommunes = await GetAllCommunesAsync();
    foreach (var p in allProvinces)
    {
        await InsertProvinceIntoLotusAsync(lotusConn, p);
        //await UpdateBboxGeometryLotusAsync(p);
        Console.WriteLine($"🎉 DONE! Đã chép tỉnh → {p.Name}");
    }
    foreach (var p in allCommunes)
    {
        await InsertCommuneIntoLotusAsync(lotusConn, p);
        Console.WriteLine($"🎉 DONE! Đã chép xã → {p.NameNew}");
    }

}

static async Task InsertProvinceIntoLotusAsync(NpgsqlConnection conn, Provinces p)
{
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        INSERT INTO public.provinces
        (
            province_id,
            admin_code,
            name,
            area_km2,
            population,
            administrative_center,
            longitude,
            latitude,
            before_merger,
            administrative_units_info,
            province_34_id,
            province_code,
            geometry,
            ""Bbox""
        )
        VALUES
        (
            @id,
            @adminCode,
            @name,
            @area,
            @pop,
            @center,
            @lng,
            @lat,
            @before,
            @adminUnits,
            @p34,
            @pcode,
            @geo,
            @bbox
        )
        ON CONFLICT (province_id) DO UPDATE SET
            admin_code = EXCLUDED.admin_code,
            name = EXCLUDED.name,
            area_km2 = EXCLUDED.area_km2,
            population = EXCLUDED.population,
            administrative_center = EXCLUDED.administrative_center,
            longitude = EXCLUDED.longitude,
            latitude = EXCLUDED.latitude,
            before_merger = EXCLUDED.before_merger,
            administrative_units_info = EXCLUDED.administrative_units_info,
            province_34_id = EXCLUDED.province_34_id,
            province_code = EXCLUDED.province_code,
            geometry = EXCLUDED.geometry,
            ""Bbox"" = EXCLUDED.""Bbox"";
    ";

    cmd.Parameters.AddWithValue("@id", p.Id);
    cmd.Parameters.AddWithValue("@adminCode", p.AdminCode);
    cmd.Parameters.AddWithValue("@name", p.Name);
    cmd.Parameters.AddWithValue("@area", p.AreaKm2);
    cmd.Parameters.AddWithValue("@pop", p.Population);
    cmd.Parameters.AddWithValue("@center", p.AdministrativeCenter);
    cmd.Parameters.AddWithValue("@lng", p.Longitude);
    cmd.Parameters.AddWithValue("@lat", p.Latitude);
    cmd.Parameters.AddWithValue("@before", p.BeforeMerger);
    cmd.Parameters.AddWithValue("@adminUnits", p.AdministrativeUnitsInfo);
    cmd.Parameters.AddWithValue("@p34", p.Province34Id);
    cmd.Parameters.AddWithValue("@pcode", p.ProvinceCode);

    // geometry
    if (p.Geometry != null)
        cmd.Parameters.AddWithValue("@geo", p.Geometry);
    else
        cmd.Parameters.AddWithValue("@geo", DBNull.Value);

    // Bbox (case-sensitive, quoted)
    if (p.Bbox != null)
        cmd.Parameters.AddWithValue("@bbox", p.Bbox.ToArray());
    else
        cmd.Parameters.AddWithValue("@bbox", DBNull.Value);

    await cmd.ExecuteNonQueryAsync();
}

static async Task InsertCommuneIntoLotusAsync(NpgsqlConnection conn, Communes c)
{
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        INSERT INTO public.communes
        (
            commune_id,
            province_id,
            commune_code,
            commune_3321_id,
            commune_internal_id,
            name,
            name_new,
            type,
            area_km2,
            population,
            longitude,
            latitude,
            before_merger,
            geometry,
            ""Bbox"",
            created_at,
            updated_at
        )
        VALUES
        (
            @id,
            @provinceId,
            @code,
            @c3321,
            @internalId,
            @name,
            @nameNew,
            @type,
            @area,
            @pop,
            @lng,
            @lat,
            @before,
            @geo,
            @bbox,
            @created,
            @updated
        )
        ON CONFLICT (commune_id) DO UPDATE SET
            province_id = EXCLUDED.province_id,
            commune_code = EXCLUDED.commune_code,
            commune_3321_id = EXCLUDED.commune_3321_id,
            commune_internal_id = EXCLUDED.commune_internal_id,
            name = EXCLUDED.name,
            name_new = EXCLUDED.name_new,
            type = EXCLUDED.type,
            area_km2 = EXCLUDED.area_km2,
            population = EXCLUDED.population,
            longitude = EXCLUDED.longitude,
            latitude = EXCLUDED.latitude,
            before_merger = EXCLUDED.before_merger,
            geometry = EXCLUDED.geometry,
            ""Bbox"" = EXCLUDED.""Bbox"",
            created_at = EXCLUDED.created_at,
            updated_at = EXCLUDED.updated_at;
    ";

    // ---- Add parameters ----
    cmd.Parameters.AddWithValue("@id", c.CommuneId);
    cmd.Parameters.AddWithValue("@provinceId", c.ProvinceId);
    cmd.Parameters.AddWithValue("@code", c.CommuneCode);
    cmd.Parameters.AddWithValue("@c3321", c.Commune3321Id);
    cmd.Parameters.AddWithValue("@internalId", c.CommuneInternalId);
    cmd.Parameters.AddWithValue("@name", c.Name);

    cmd.Parameters.AddWithValue("@nameNew", (object?)c.NameNew ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@type", (object?)c.Type ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@area", (object?)c.AreaKm2 ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@pop", (object?)c.Population ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@lng", (object?)c.Longitude ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@lat", (object?)c.Latitude ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@before", (object?)c.BeforeMerger ?? DBNull.Value);

    // geometry
    if (c.Geometry != null)
        cmd.Parameters.AddWithValue("@geo", c.Geometry);
    else
        cmd.Parameters.AddWithValue("@geo", DBNull.Value);

    // Bbox (case-sensitive)
    if (c.Bbox != null)
        cmd.Parameters.AddWithValue("@bbox", c.Bbox.ToArray());
    else
        cmd.Parameters.AddWithValue("@bbox", DBNull.Value);

    cmd.Parameters.AddWithValue("@created", (object?)c.CreatedAt ?? DBNull.Value);
    cmd.Parameters.AddWithValue("@updated", (object?)c.UpdatedAt ?? DBNull.Value);

    await cmd.ExecuteNonQueryAsync();
}


async Task UpdateBboxGeometryLotusAsync(Provinces p)
{
    await using var conn = await PgHelper.GetConn(true);
    await using var cmd = conn.CreateCommand();

    cmd.CommandText = @"
        UPDATE provinces
        SET
          ""Bbox"" = @bbox,
            geometry = @geo
        WHERE province_id = @id;
    ";

    cmd.Parameters.AddWithValue("@id", p.Id);

    // bbox → double[]
    if (p.Bbox != null)
        cmd.Parameters.AddWithValue("@bbox", p.Bbox.ToArray());
    else
        cmd.Parameters.AddWithValue("@bbox", DBNull.Value);

    // geometry → json / string / bytea (tùy kiểu bạn đang lưu)
    if (p.Geometry != null)
        cmd.Parameters.AddWithValue("@geo", p.Geometry);
    else
        cmd.Parameters.AddWithValue("@geo", DBNull.Value);

    await cmd.ExecuteNonQueryAsync();
}

#endregion


