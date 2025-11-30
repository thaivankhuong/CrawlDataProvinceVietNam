using Npgsql;
using Npgsql.NetTopologySuite;

namespace CrawlDataProvinceVietNam.Helper
{
    public static class PgHelper
    {
        private static readonly string _connStr =
            "Host=localhost;Port=5432;Database=VietNamMapData;Username=postgres;Password=Ngaythangnam123;";

        private static readonly string _connLotusStr =
          "Host=localhost;Port=5432;Database=LotusDharmaDb;Username=postgres;Password=Ngaythangnam123;";

        private static NpgsqlDataSource? _crawlDS;
        private static NpgsqlDataSource? _lotusDS;

        public static NpgsqlDataSource GetDataSource(bool isLotus = false)
        {
            if (isLotus)
            {
                if (_lotusDS == null)
                {
                    var builder = new NpgsqlDataSourceBuilder(_connLotusStr);
                    builder.UseNetTopologySuite();
                    _lotusDS = builder.Build();
                }
                return _lotusDS;
            }
            else
            {
                if (_crawlDS == null)
                {
                    var builder = new NpgsqlDataSourceBuilder(_connStr);
                    builder.UseNetTopologySuite();
                    _crawlDS = builder.Build();
                }
                return _crawlDS;
            }
        }
     
        public static async Task<NpgsqlConnection> GetConn(bool isLotus = false)
        {
            var ds = GetDataSource(isLotus);
            return await ds.OpenConnectionAsync();
        }
    }
}
