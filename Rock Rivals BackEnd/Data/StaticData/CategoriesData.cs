// using Rock_Rivals_BackEnd.Models.Questions;

// namespace Rock_Rivals_BackEnd.Data.StaticData;

// public static class CategoriesData
// {
//     public static readonly List<Category> Categories = new()
//     {
//         new Category
//         {
//             Id = 1,
//             Name = "70s Rock",
//             Description = "Classic rock hits from the 1970s"
//         },
//         new Category
//         {
//             Id = 2,
//             Name = "Metallica",
//             Description = "Everything about the legendary metal band"
//         },
//         new Category
//         {
//             Id = 3,
//             Name = "Guess the Guitar",
//             Description = "Identify famous guitars and guitarists"
//         },
//         new Category
//         {
//             Id = 4,
//             Name = "Album Covers",
//             Description = "Recognize iconic album artwork"
//         },
//         new Category
//         {
//             Id = 5,
//             Name = "Guess the Concert",
//             Description = "Famous concerts and live performances"
//         },
//         new Category
//         {
//             Id = 6,
//             Name = "80s Metal",
//             Description = "Heavy metal hits from the 1980s"
//         }
//     };

//     public static Category? GetCategoryById(int categoryId)
//     {
//         return Categories.FirstOrDefault(c => c.Id == categoryId);
//     }

//     public static List<Category> GetAllCategories()
//     {
//         return Categories;
//     }
// } 