using NetTopologySuite.Geometries;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CrawlDataProvinceVietNam.Model
{
    public class Communes
    {
        public int CommuneId { get; set; }           // id từ API ptracuu
        public int ProvinceId { get; set; } 
        public string CommuneCode { get; set; } = string.Empty;         // ma: "0665"
        public string Commune3321Id { get; set; } = string.Empty;       // xa3321.1814
        public string CommuneInternalId { get; set; } = string.Empty;   // từ "maxa"
        public string Name { get; set; } = string.Empty;
        public string? NameNew { get; set; }
        public string? Type { get; set; }
        public double? AreaKm2 { get; set; }
        public long? Population { get; set; }
        public double? Longitude { get; set; }
        public double? Latitude { get; set; }
        public string? BeforeMerger { get; set; }
        public MultiPolygon? Geometry { get; set; }
        public List<double> Bbox { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }


    public class HcUnit
    {
        public int Id { get; set; }
        public int Matinh { get; set; }
        public string Ma { get; set; }
        public string Tentinh { get; set; }
        public string Loai { get; set; }
        public string Tenhc { get; set; }
        public string Cay { get; set; }
        public double DientichKm2 { get; set; }
        public string DansoNguoi { get; set; }
        public string TrungTamHc { get; set; }
        public double KinhDo { get; set; }
        public double ViDo { get; set; }
        public string TruocSapNhap { get; set; }
        public int Maxa { get; set; }
        public string Khoa { get; set; }
    }

    public class HcUnitRaw
    {
        public int id { get; set; }
        public int matinh { get; set; }
        public string ma { get; set; }
        public string tentinh { get; set; }
        public string loai { get; set; }
        public string tenhc { get; set; }
        public string cay { get; set; }
        public JsonElement Dientichkm2 { get; set; }
        public string dansonguoi { get; set; }
        public string trungtamhc { get; set; }
        public double kinhdo { get; set; }
        public double vido { get; set; }
        public string truocsapnhap { get; set; }
        public int maxa { get; set; }
        public string khoa { get; set; }
    }


    public class XaGeometry
    {
        public string Type { get; set; }
        public List<double> Bbox { get; set; }
        public List<XaFeature> Features { get; set; }
    }

    public class XaFeature
    {
        public string Type { get; set; }
        public string Id { get; set; }
        public List<double> Bbox { get; set; }
        public XaGeometryData Geometry { get; set; }
        public XaProperties Properties { get; set; }
    }

    public class XaGeometryData
    {
        public string Type { get; set; }

        // MultiPolygon → 4 cấp depth
        public List<List<List<List<double>>>> Coordinates { get; set; }
    }

    public class XaProperties
    {
        public int Ma1 { get; set; }
        public string Matinhxa { get; set; }
    }


}
