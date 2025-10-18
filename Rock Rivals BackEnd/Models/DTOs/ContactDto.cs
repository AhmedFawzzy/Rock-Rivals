namespace Rock_Rivals_BackEnd.Models.DTOs
{
    public class ContactDto
    {
        public string name { get; set; }
        public string phone { get; set; }
        public string email { get; set; }
        public string subject { get; set; }


        public string message { get; set; }
        public string? applicationid { get; set; }
        public string lang { get; set; }
    }
}
