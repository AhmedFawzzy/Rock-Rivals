namespace Rock_Rivals_BackEnd.Models.DTOs
{
    public class DocumentsDto
    {
        public int id { get; set; }
        public string doc_title { get; set; }
        public string sub_title { get; set; }
        public string doc_date { get; set; }
        public Guid section { get; set; }
        public string section_name { get; set; }
        public string is_section_homepage { get; set; }
        public int album_id { get; set; }
        public string page_title { get; set; }
        public string page_desc { get; set; }
        public string page_keywords { get; set; }
        public string friendly_url { get; set; }
        public string physical_url { get; set; }
        public int typeof_url { get; set; }
        public int is_publish { get; set; }
        public int language { get; set; }
        public string language_name { get; set; }
        public Guid section_id { get; set; }
        public int visible { get; set; }
        public string document_type { get; set; }
        public string auto_url { get; set; }
        public string url { get; set; }
    }

}
