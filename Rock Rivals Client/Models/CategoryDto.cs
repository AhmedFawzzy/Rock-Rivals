namespace Rock_Rivals_Client.Models;

public class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int IsActive { get; set; }
    public int? ParentId { get; set; }
    public int IsEnabled { get; set; }
    public string? ImageFileName { get; set; }
    public string? ImageUrl { get; set; }
}
