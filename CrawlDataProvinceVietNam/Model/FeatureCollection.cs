using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CrawlDataProvinceVietNam.Model
{
    public class FeatureCollection
    {
        public string Type { get; set; }
        public List<FeatureItem> Features { get; set; }
    }
    public class FeatureItem
    {
        public string Type { get; set; }
        public string Id { get; set; }
        public GeometryData Geometry { get; set; }
        public FeatureProperties Properties { get; set; }
    }

    public class FeatureProperties
    {
        public string Matinh { get; set; }
    }
    public class GeometryData
    {
        public string Type { get; set; }
        public object Coordinates { get; set; }
    }
}
