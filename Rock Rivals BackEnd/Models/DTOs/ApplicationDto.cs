namespace Rock_Rivals_BackEnd.Models.DTOs
{
    public class ApplicationDto
    {
        public string application_id { get; set; }
        public string application_name { get; set; }
        public DateTime create_date { get; set; }
        public DateTime expiry_date { get; set; }
        public int is_enabled { get; set; }
        public string description { get; set; }
        public int is_mandatory { get; set; }
        public string latestversion { get; set; }
        public string playstore_link { get; set; }
        public string ios_version { get; set; }
        public string applestore_link { get; set; }
        public int ios_is_mandatory { get; set; }

        public int type { get; set; }

    }
}
