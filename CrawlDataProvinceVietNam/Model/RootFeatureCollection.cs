using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CrawlDataProvinceVietNam.Model
{
    public class RootFeatureCollection
    {
        public string Type { get; set; }
        public List<double> Bbox { get; set; }
        public List<Feature> Features { get; set; }
    }

    public class Feature
    {
        public string Type { get; set; }
        public List<double> Bbox { get; set; }
        public Geometry Geometry { get; set; }
        public string Id { get; set; }
        public FeatureProperties Properties { get; set; }
    }


    public class Geometry
    {
        public string Type { get; set; }

        // MultiPolygon = List<List<List<List<double>>>>
        //   MultiPolygon
        //     Polygon[]
        //       LinearRing[]
        //         Point[x,y]
        public List<List<List<List<double>>>> Coordinates { get; set; }
    }

}
