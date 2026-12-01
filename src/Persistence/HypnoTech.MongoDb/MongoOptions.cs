namespace HypnoTech.MongoDb
{
    public class MongoOptions
    {
        private string _connectionString;

        public bool UseMongo { get; set; }
        public string Server { get; set; }
        public int Port { get; set; }
        public string Database { get; set; }

        public string ConnectionString
        {
            get => string.IsNullOrWhiteSpace(_connectionString)
                ? $"mongodb://{Server}:{Port}"
                : _connectionString;
            set => _connectionString = value;
        }
    }
}
