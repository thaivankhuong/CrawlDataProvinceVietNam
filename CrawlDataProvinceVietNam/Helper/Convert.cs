using CrawlDataProvinceVietNam.Model;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;
using Newtonsoft.Json;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace CrawlDataProvinceVietNam.Helper
{
    public static class ConvertHelper
    {
        public static Province Convert(ProvinceRaw raw)
        {
            return new Province
            {
                Id = raw.id,
                Mahc = raw.mahc,
                Tentinh = raw.tentinh,
                DientichKm2 = raw.dientichkm2,
                DansoNguoi = raw.dansonguoi,
                TrungTamHc = raw.trungtamhc,
                KinhDo = raw.kinhdo,
                ViDo = raw.vido,
                TruocSapNhap = raw.truocsapnhap,
                Con = raw.con
            };
        }
        public static HcUnit ConvertHcUnit(HcUnitRaw raw)
        {
            double? area = null;
            try
            {
                if (raw.Dientichkm2.ValueKind == JsonValueKind.Number)
                {
                    area = raw.Dientichkm2.GetDouble();
                }
                else if (raw.Dientichkm2.ValueKind == JsonValueKind.String)
                {
                    var str = raw.Dientichkm2.GetString();
                    if (!string.IsNullOrWhiteSpace(str))
                    {
                        str = str.Replace(".", "").Replace(",", ".");
                        if (double.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                            area = val;
                    }
                }
            }
            catch { /* ignore */ }

            return new HcUnit
            {
                Id = raw.id,
                Matinh = raw.matinh,
                Ma = raw.ma,
                Tentinh = raw.tentinh,
                Loai = raw.loai,
                Tenhc = raw.tenhc,
                Cay = raw.cay,
                DientichKm2 = ParseArea(area.ToString()),
                DansoNguoi = raw.dansonguoi,
                TrungTamHc = raw.trungtamhc,
                KinhDo = raw.kinhdo,
                ViDo = raw.vido,
                TruocSapNhap = raw.truocsapnhap,
                Maxa = raw.maxa,
                Khoa = raw.khoa
            };
        }
        public static Provinces ConvertToCleanModel(Province raw)
        {
            return new Provinces
            {
                Id = raw.Id,

                // Mã hành chính quốc gia
                AdminCode = raw.Mahc,

                // Tên tỉnh
                Name = raw.Tentinh ?? string.Empty,

                // Diện tích "3.359,80" → 3359.80
                AreaKm2 = ParseArea(raw.DientichKm2),

                // Dân số "8.718.000" → 8718000
                Population = ParsePopulation(raw.DansoNguoi),

                // Trung tâm hành chính
                AdministrativeCenter = raw.TrungTamHc ?? string.Empty,

                // Tọa độ
                Longitude = raw.KinhDo,
                Latitude = raw.ViDo,

                // Trước sáp nhập
                BeforeMerger = raw.TruocSapNhap ?? string.Empty,

                // Ghi chú số lượng đơn vị hành chính
                AdministrativeUnitsInfo = raw.Con ?? string.Empty,

                // ID tỉnh trong hệ thống bando (tinh34.xx)
                Province34Id = raw.MaTinh34XX ?? string.Empty,

                // ProvinceCode = Mahc dưới dạng string
                ProvinceCode = raw.Mahc.ToString(),

                // Geometry
                Geometry = raw.Geometry
            };
        }

        private static double ParseArea(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return 0;

            // Xóa dấu . trong phần nghìn, đổi dấu phẩy thành dấu chấm
            input = input.Replace(".", "").Replace(",", ".");

            return double.TryParse(input, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var value)
                ? value : 0;
        }

        private static long ParsePopulation(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return 0;

            input = input.Replace(".", "");

            return long.TryParse(input, out var value) ? value : 0;
        }

        public static MultiPolygon? ConvertProvinceGeometry(RootFeatureCollection geo)
        {
            if (geo?.Features == null || geo.Features.Count == 0)
                return null;

            var f = geo.Features[0];

            if (f.Geometry == null)
                return null;

            var geoJson = new
            {
                type = "Feature",
                id = f.Id,
                bbox = f.Bbox,
                geometry = new
                {
                    type = f.Geometry.Type,
                    coordinates = f.Geometry.Coordinates
                },
                properties = f.Properties
            };

            var json = JsonConvert.SerializeObject(geoJson);
            var reader = new GeoJsonReader();
            var feature = reader.Read<NetTopologySuite.Features.Feature>(json);
            var geom = feature.Geometry;

            if (geom is MultiPolygon mp)
            {
                mp.SRID = 4326;
                return mp;
            }
            else if (geom is Polygon poly)
            {
                var factory = poly.Factory ?? GeometryFactory.Default;
                var mp2 = factory.CreateMultiPolygon(new[] { poly });
                mp2.SRID = 4326;
                return mp2;
            }

            return null;
        }


        public static (MultiPolygon? Geometry, List<double>? Bbox) ConvertXaGeometry(XaGeometry geo)
        {
            if (geo == null || geo.Features == null || geo.Features.Count == 0)
                return (null, null);

            var feature = geo.Features[0];

            // Build GeoJSON đúng chuẩn RFC7946
            var geoJson = new
            {
                type = "Feature",
                id = feature.Id,
                bbox = feature.Bbox,
                geometry = new
                {
                    type = feature.Geometry.Type,
                    coordinates = feature.Geometry.Coordinates
                },
                properties = feature.Properties
            };

            string json = JsonConvert.SerializeObject(geoJson);

            var reader = new GeoJsonReader();
            var ntsFeature = reader.Read<NetTopologySuite.Features.Feature>(json);

            var geom = ntsFeature?.Geometry;

            MultiPolygon? mp = null;

            if (geom is MultiPolygon multi)
                mp = multi;
            else if (geom is Polygon poly)
                mp = poly.Factory.CreateMultiPolygon(new[] { poly });

            if (mp != null)
                mp.SRID = 4326;

            List<double>? bbox = null;
            if (feature.Bbox != null && feature.Bbox.Count >= 4)
                bbox = feature.Bbox.ToList();

            return (mp, bbox);
        }

        public static MultiPolygon? ConvertToMultiPolygon(XaGeometry geo)
        {
            if (geo == null || geo.Features == null || geo.Features.Count == 0)
                return null;

            var feature = geo.Features[0];

            if (feature.Geometry == null)
                return null;

            // Build GeoJSON đúng chuẩn
            var geoJson = new
            {
                type = "Feature",
                id = feature.Id,
                bbox = feature.Bbox,
                geometry = new
                {
                    type = feature.Geometry.Type,
                    coordinates = feature.Geometry.Coordinates
                },
                properties = feature.Properties
            };

            string json = JsonConvert.SerializeObject(geoJson);

            var reader = new GeoJsonReader();
            var ntsFeature = reader.Read<NetTopologySuite.Features.Feature>(json);

            var geom = ntsFeature?.Geometry;

            if (geom == null)
                return null;

            MultiPolygon? mp = null;

            if (geom is MultiPolygon multi)
                mp = multi;
            else if (geom is Polygon poly)
                mp = poly.Factory.CreateMultiPolygon(new[] { poly });

            if (mp != null)
                mp.SRID = 4326;

            return mp;
        }


    }
}
