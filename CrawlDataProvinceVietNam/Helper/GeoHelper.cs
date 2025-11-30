using System;
using System.Collections.Generic;
using System.Linq;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CrawlDataProvinceVietNam.Helper
{
    public static class GeoHelper
    {
        /// <summary>
        /// Convert raw pread_json (FeatureCollection) string -> MultiPolygon + bbox (List&lt;double&gt;).
        /// Uses Newtonsoft JObject to avoid casing/shape issues.
        /// Returns (geometry, bbox) where geometry is MultiPolygon (SRID=4326) or null if not found.
        /// </summary>
        public static (MultiPolygon? Geometry, List<double>? Bbox) ConvertXaGeometryFromJson(string geometryJson)
        {
            if (string.IsNullOrWhiteSpace(geometryJson))
                return (null, null);

            var root = JObject.Parse(geometryJson);

            var features = root["features"] as JArray;
            if (features == null || features.Count == 0)
                return (null, null);

            var f = (JObject)features[0];

            var featureObj = new JObject
            {
                ["type"] = "Feature",
                ["id"] = f["id"],
                ["bbox"] = f["bbox"],
                ["geometry"] = f["geometry"],
                ["properties"] = f["properties"]
            };

            var featureJson = featureObj.ToString(Formatting.None);

            var reader = new GeoJsonReader();
            var ntsFeature = reader.Read<NetTopologySuite.Features.Feature>(featureJson);

            var geom = ntsFeature?.Geometry;
            var mp = NormalizeToMultiPolygon(geom);

            if (mp == null)
                return (null, null);

            // parse bbox
            List<double>? bbox = null;

            JToken? bboxTok = f["bbox"] ?? root["bbox"];
            if (bboxTok is JArray arr && arr.Count >= 4)
                bbox = arr.Select(v => (double)v).ToList();

            return (mp, bbox);
        }


        private static MultiPolygon? NormalizeToMultiPolygon(Geometry geom)
        {
            if (geom == null)
                return null;

            // 1) Sẵn là MultiPolygon → OK
            if (geom is MultiPolygon mp)
            {
                if (mp.SRID == 0) mp.SRID = 4326;
                return mp;
            }

            // 2) Trường hợp là Polygon → bọc lại
            if (geom is Polygon poly)
            {
                var factory = poly.Factory ?? GeometryFactory.Default;
                var mp2 = factory.CreateMultiPolygon(new[] { poly });
                mp2.SRID = 4326;
                return mp2;
            }

            // 3) Trường hợp là GeometryCollection → trích Polygon
            if (geom is GeometryCollection gc)
            {
                var polys = new List<Polygon>();

                for (int i = 0; i < gc.NumGeometries; i++)
                {
                    if (gc.GetGeometryN(i) is Polygon p)
                        polys.Add(p);
                }

                if (polys.Count > 0)
                {
                    var factory = polys[0].Factory ?? GeometryFactory.Default;
                    var mp3 = factory.CreateMultiPolygon(polys.ToArray());
                    mp3.SRID = 4326;
                    return mp3;
                }
            }

            // 4) Không phải polygon → bỏ
            return null;
        }

    }
}
