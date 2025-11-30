using NetTopologySuite.Geometries;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CrawlDataProvinceVietNam.Model
{
    public class Province
    {
        public int Id { get; set; }
        public int Mahc { get; set; }
        public string Tentinh { get; set; }
        public string DientichKm2 { get; set; }
        public string DansoNguoi { get; set; }
        public string TrungTamHc { get; set; }
        public double KinhDo { get; set; }
        public double ViDo { get; set; }
        public string TruocSapNhap { get; set; }
        public string Con { get; set; }
        public string MaTinh34XX { get; set; }
        public MultiPolygon? Geometry { get; set; }
    }

    public class ProvinceRaw
    {
        public int id { get; set; }
        public int mahc { get; set; }
        public string tentinh { get; set; }
        public string dientichkm2 { get; set; }
        public string dansonguoi { get; set; }
        public string trungtamhc { get; set; }
        public double kinhdo { get; set; }
        public double vido { get; set; }
        public string truocsapnhap { get; set; }
        public string con { get; set; }
    }

    public class Provinces
    {
        public int Id { get; set; }
        // Mã hành chính quốc gia
        public int AdminCode { get; set; }
        // Tên tỉnh
        public string Name { get; set; } = string.Empty;

        // Diện tích (km2)
        public double AreaKm2 { get; set; }

        // Dân số (người)
        public long Population { get; set; }

        // Trung tâm hành chính
        public string AdministrativeCenter { get; set; } = string.Empty;

        // Tọa độ trung tâm tỉnh
        public double Longitude { get; set; }
        public double Latitude { get; set; }

        // Thông tin trước sáp nhập
        public string BeforeMerger { get; set; } = string.Empty;

        // Thông tin số lượng đơn vị hành chính
        public string AdministrativeUnitsInfo { get; set; } = string.Empty;

        // ID trong hệ thống bando (tinh34.xx)
        public string Province34Id { get; set; } = string.Empty;

        // Mã tỉnh dạng chuỗi
        public string ProvinceCode { get; set; } = string.Empty;

        // Geometry MultiPolygon
        public NetTopologySuite.Geometries.MultiPolygon? Geometry { get; set; }
        public List<double> Bbox { get; set; }
    }

}
