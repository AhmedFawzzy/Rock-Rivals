// using Rock_Rivals_BackEnd.Models.Questions;

// namespace Rock_Rivals_BackEnd.Data.StaticData;

// public static class QuestionsData
// {
//     public static readonly List<QuestionCard> Questions = new()
//     {
//         // 70s Rock Category (ID: 1)
//         new QuestionCard
//         {
//             Id = 1,
//             CategoryId = 1,
//             Question = "Which band released the album 'Led Zeppelin IV' in 1971?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 1, Text = "Deep Purple", IsCorrect = false },
//                 new Answer { Id = 2, Text = "Led Zeppelin", IsCorrect = true },
//                 new Answer { Id = 3, Text = "Black Sabbath", IsCorrect = false },
//                 new Answer { Id = 4, Text = "Pink Floyd", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 100
//         },
//         new QuestionCard
//         {
//             Id = 2,
//             CategoryId = 1,
//             Question = "What year was Pink Floyd's 'Dark Side of the Moon' released?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 5, Text = "1972", IsCorrect = false },
//                 new Answer { Id = 6, Text = "1973", IsCorrect = true },
//                 new Answer { Id = 7, Text = "1974", IsCorrect = false },
//                 new Answer { Id = 8, Text = "1975", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 150
//         },
//         new QuestionCard
//         {
//             Id = 3,
//             CategoryId = 1,
//             Question = "Who was the lead vocalist of Queen?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 9, Text = "David Bowie", IsCorrect = false },
//                 new Answer { Id = 10, Text = "Freddie Mercury", IsCorrect = true },
//                 new Answer { Id = 11, Text = "Robert Plant", IsCorrect = false },
//                 new Answer { Id = 12, Text = "Mick Jagger", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 200
//         },
//         new QuestionCard
//         {
//             Id = 4,
//             CategoryId = 1,
//             Question = "Which song contains the lyrics 'So you think you can tell Heaven from Hell'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 13, Text = "Wish You Were Here", IsCorrect = true },
//                 new Answer { Id = 14, Text = "Comfortably Numb", IsCorrect = false },
//                 new Answer { Id = 15, Text = "Money", IsCorrect = false },
//                 new Answer { Id = 16, Text = "Time", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0,
//             Points = 250
//         },
//         new QuestionCard
//         {
//             Id = 5,
//             CategoryId = 1,
//             Question = "What was Fleetwood Mac's best-selling album of the 1970s?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 17, Text = "Fleetwood Mac", IsCorrect = false },
//                 new Answer { Id = 18, Text = "Rumours", IsCorrect = true },
//                 new Answer { Id = 19, Text = "Tusk", IsCorrect = false },
//                 new Answer { Id = 20, Text = "Mystery to Me", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 100
//         },
//         new QuestionCard
//         {
//             Id = 6,
//             CategoryId = 1,
//             Question = "Which band recorded 'Hotel California'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 21, Text = "The Eagles", IsCorrect = true },
//                 new Answer { Id = 22, Text = "Lynyrd Skynyrd", IsCorrect = false },
//                 new Answer { Id = 23, Text = "The Doobie Brothers", IsCorrect = false },
//                 new Answer { Id = 24, Text = "America", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0,
//             Points = 150
//         },
//         new QuestionCard
//         {
//             Id = 7,
//             CategoryId = 1,
//             Question = "Who was the drummer for The Who during the 1970s?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 25, Text = "John Bonham", IsCorrect = false },
//                 new Answer { Id = 26, Text = "Keith Moon", IsCorrect = true },
//                 new Answer { Id = 27, Text = "Neil Peart", IsCorrect = false },
//                 new Answer { Id = 28, Text = "Ginger Baker", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 300
//         },
//         new QuestionCard
//         {
//             Id = 8,
//             CategoryId = 1,
//             Question = "Which album features the song 'Stairway to Heaven'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 29, Text = "Led Zeppelin III", IsCorrect = false },
//                 new Answer { Id = 30, Text = "Led Zeppelin IV", IsCorrect = true },
//                 new Answer { Id = 31, Text = "Houses of the Holy", IsCorrect = false },
//                 new Answer { Id = 32, Text = "Physical Graffiti", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 150
//         },
//         new QuestionCard
//         {
//             Id = 9,
//             CategoryId = 1,
//             Question = "What was Black Sabbath's debut album called?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 33, Text = "Paranoid", IsCorrect = false },
//                 new Answer { Id = 34, Text = "Black Sabbath", IsCorrect = true },
//                 new Answer { Id = 35, Text = "Master of Reality", IsCorrect = false },
//                 new Answer { Id = 36, Text = "Vol. 4", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 200
//         },
//         new QuestionCard
//         {
//             Id = 10,
//             CategoryId = 1,
//             Question = "Which Yes album featured the epic song 'Close to the Edge'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 37, Text = "Fragile", IsCorrect = false },
//                 new Answer { Id = 38, Text = "Close to the Edge", IsCorrect = true },
//                 new Answer { Id = 39, Text = "The Yes Album", IsCorrect = false },
//                 new Answer { Id = 40, Text = "Tales from Topographic Oceans", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 350
//         },

//         // Metallica Category (ID: 2)
//         new QuestionCard
//         {
//             Id = 11,
//             CategoryId = 2,
//             Question = "What was Metallica's first studio album?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 41, Text = "Ride the Lightning", IsCorrect = false },
//                 new Answer { Id = 42, Text = "Kill 'Em All", IsCorrect = true },
//                 new Answer { Id = 43, Text = "Master of Puppets", IsCorrect = false },
//                 new Answer { Id = 44, Text = "And Justice for All", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 150
//         },
//         new QuestionCard
//         {
//             Id = 12,
//             CategoryId = 2,
//             Question = "Who was Metallica's original lead guitarist before Kirk Hammett?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 45, Text = "Dave Mustaine", IsCorrect = true },
//                 new Answer { Id = 46, Text = "Jeff Hanneman", IsCorrect = false },
//                 new Answer { Id = 47, Text = "Gary Holt", IsCorrect = false },
//                 new Answer { Id = 48, Text = "Alex Skolnick", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0,
//             Points = 250
//         },
//         new QuestionCard
//         {
//             Id = 13,
//             CategoryId = 2,
//             Question = "Which album features the song 'Enter Sandman'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 49, Text = "Master of Puppets", IsCorrect = false },
//                 new Answer { Id = 50, Text = "Metallica (Black Album)", IsCorrect = true },
//                 new Answer { Id = 51, Text = "Load", IsCorrect = false },
//                 new Answer { Id = 52, Text = "Reload", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1,
//             Points = 100
//         },
//         new QuestionCard
//         {
//             Id = 14,
//             CategoryId = 2,
//             Question = "What year was 'Master of Puppets' released?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 53, Text = "1985", IsCorrect = false },
//                 new Answer { Id = 54, Text = "1986", IsCorrect = true },
//                 new Answer { Id = 55, Text = "1987", IsCorrect = false },
//                 new Answer { Id = 56, Text = "1988", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 15,
//             CategoryId = 2,
//             Question = "Who was Metallica's bassist who died in a bus crash in 1986?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 57, Text = "Jason Newsted", IsCorrect = false },
//                 new Answer { Id = 58, Text = "Cliff Burton", IsCorrect = true },
//                 new Answer { Id = 59, Text = "Robert Trujillo", IsCorrect = false },
//                 new Answer { Id = 60, Text = "Ron McGovney", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 16,
//             CategoryId = 2,
//             Question = "Which song starts with the lyrics 'Exit light, enter night'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 61, Text = "Enter Sandman", IsCorrect = true },
//                 new Answer { Id = 62, Text = "Fade to Black", IsCorrect = false },
//                 new Answer { Id = 63, Text = "Nothing Else Matters", IsCorrect = false },
//                 new Answer { Id = 64, Text = "The Unforgiven", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0
//         },
//         new QuestionCard
//         {
//             Id = 17,
//             CategoryId = 2,
//             Question = "What is the longest song on 'Master of Puppets' album?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 65, Text = "Master of Puppets", IsCorrect = false },
//                 new Answer { Id = 66, Text = "Orion", IsCorrect = true },
//                 new Answer { Id = 67, Text = "Welcome Home (Sanitarium)", IsCorrect = false },
//                 new Answer { Id = 68, Text = "The Thing That Should Not Be", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 18,
//             CategoryId = 2,
//             Question = "Which Metallica album was their first to debut at #1 on the Billboard 200?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 69, Text = "...And Justice for All", IsCorrect = false },
//                 new Answer { Id = 70, Text = "Metallica (Black Album)", IsCorrect = true },
//                 new Answer { Id = 71, Text = "Load", IsCorrect = false },
//                 new Answer { Id = 72, Text = "ReLoad", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },

//         // Guess the Guitar Category (ID: 3)
//         new QuestionCard
//         {
//             Id = 19,
//             CategoryId = 3,
//             Question = "Which guitarist is famous for playing a Gibson Les Paul called 'Lucy'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 73, Text = "Jimmy Page", IsCorrect = false },
//                 new Answer { Id = 74, Text = "Slash", IsCorrect = true },
//                 new Answer { Id = 75, Text = "Ace Frehley", IsCorrect = false },
//                 new Answer { Id = 76, Text = "Randy Rhoads", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 20,
//             CategoryId = 3,
//             Question = "What type of guitar is Eddie Van Halen's 'Frankenstrat'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 77, Text = "Fender Stratocaster body", IsCorrect = true },
//                 new Answer { Id = 78, Text = "Gibson Les Paul", IsCorrect = false },
//                 new Answer { Id = 79, Text = "Fender Telecaster", IsCorrect = false },
//                 new Answer { Id = 80, Text = "Gibson SG", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0
//         },
//         new QuestionCard
//         {
//             Id = 21,
//             CategoryId = 3,
//             Question = "Which guitarist played a double-neck Gibson EDS-1275?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 81, Text = "Jimmy Page", IsCorrect = true },
//                 new Answer { Id = 82, Text = "Alex Lifeson", IsCorrect = false },
//                 new Answer { Id = 83, Text = "Don Felder", IsCorrect = false },
//                 new Answer { Id = 84, Text = "All of the above", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0
//         },
//         new QuestionCard
//         {
//             Id = 22,
//             CategoryId = 3,
//             Question = "What was the name of Jimi Hendrix's white Fender Stratocaster?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 85, Text = "Blackie", IsCorrect = false },
//                 new Answer { Id = 86, Text = "The Beast", IsCorrect = false },
//                 new Answer { Id = 87, Text = "The White Strat", IsCorrect = true },
//                 new Answer { Id = 88, Text = "Woodstock", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 2
//         },
//         new QuestionCard
//         {
//             Id = 23,
//             CategoryId = 3,
//             Question = "Which guitarist is known for his extensive use of the Gibson Flying V?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 89, Text = "Michael Schenker", IsCorrect = true },
//                 new Answer { Id = 90, Text = "Angus Young", IsCorrect = false },
//                 new Answer { Id = 91, Text = "Tony Iommi", IsCorrect = false },
//                 new Answer { Id = 92, Text = "Dave Murray", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0
//         },

//         // Album Covers Category (ID: 4)
//         new QuestionCard
//         {
//             Id = 24,
//             CategoryId = 4,
//             Question = "Which album features a prism dispersing white light into a rainbow?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 93, Text = "The Wall", IsCorrect = false },
//                 new Answer { Id = 94, Text = "Dark Side of the Moon", IsCorrect = true },
//                 new Answer { Id = 95, Text = "Wish You Were Here", IsCorrect = false },
//                 new Answer { Id = 96, Text = "Animals", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 25,
//             CategoryId = 4,
//             Question = "Which band's album cover features a baby swimming underwater?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 97, Text = "Pearl Jam", IsCorrect = false },
//                 new Answer { Id = 98, Text = "Nirvana", IsCorrect = true },
//                 new Answer { Id = 99, Text = "Soundgarden", IsCorrect = false },
//                 new Answer { Id = 100, Text = "Alice in Chains", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 26,
//             CategoryId = 4,
//             Question = "Which album cover shows the band crossing Abbey Road?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 101, Text = "Sgt. Pepper's", IsCorrect = false },
//                 new Answer { Id = 102, Text = "Abbey Road", IsCorrect = true },
//                 new Answer { Id = 103, Text = "Revolver", IsCorrect = false },
//                 new Answer { Id = 104, Text = "White Album", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 27,
//             CategoryId = 4,
//             Question = "Which album features a large inflatable pig floating over a power station?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 105, Text = "Animals", IsCorrect = true },
//                 new Answer { Id = 106, Text = "The Wall", IsCorrect = false },
//                 new Answer { Id = 107, Text = "Dark Side of the Moon", IsCorrect = false },
//                 new Answer { Id = 108, Text = "Meddle", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 0
//         },

//         // Guess the Concert Category (ID: 5)
//         new QuestionCard
//         {
//             Id = 28,
//             CategoryId = 5,
//             Question = "Which festival is famous for Jimi Hendrix's performance of 'The Star-Spangled Banner'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 109, Text = "Monterey Pop", IsCorrect = false },
//                 new Answer { Id = 110, Text = "Woodstock", IsCorrect = true },
//                 new Answer { Id = 111, Text = "Newport Folk Festival", IsCorrect = false },
//                 new Answer { Id = 112, Text = "Isle of Wight", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 29,
//             CategoryId = 5,
//             Question = "Which concert was called 'The Greatest Rock and Roll Concert Ever'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 113, Text = "Live Aid", IsCorrect = false },
//                 new Answer { Id = 114, Text = "The Concert for Bangladesh", IsCorrect = true },
//                 new Answer { Id = 115, Text = "Woodstock", IsCorrect = false },
//                 new Answer { Id = 116, Text = "Monterey Pop", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 30,
//             CategoryId = 5,
//             Question = "At which venue did Led Zeppelin record 'The Song Remains the Same'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 117, Text = "Royal Albert Hall", IsCorrect = false },
//                 new Answer { Id = 118, Text = "Madison Square Garden", IsCorrect = true },
//                 new Answer { Id = 119, Text = "Wembley Stadium", IsCorrect = false },
//                 new Answer { Id = 120, Text = "The Fillmore", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },

//         // 80s Metal Category (ID: 6)
//         new QuestionCard
//         {
//             Id = 31,
//             CategoryId = 6,
//             Question = "Which band released 'Number of the Beast' in 1982?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 121, Text = "Judas Priest", IsCorrect = false },
//                 new Answer { Id = 122, Text = "Iron Maiden", IsCorrect = true },
//                 new Answer { Id = 123, Text = "Black Sabbath", IsCorrect = false },
//                 new Answer { Id = 124, Text = "Dio", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 32,
//             CategoryId = 6,
//             Question = "What was Def Leppard's best-selling album of the 1980s?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 125, Text = "High 'n' Dry", IsCorrect = false },
//                 new Answer { Id = 126, Text = "Hysteria", IsCorrect = true },
//                 new Answer { Id = 127, Text = "Pyromania", IsCorrect = false },
//                 new Answer { Id = 128, Text = "On Through the Night", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 33,
//             CategoryId = 6,
//             Question = "Which guitarist played the famous solo in 'Crazy Train'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 129, Text = "Jake E. Lee", IsCorrect = false },
//                 new Answer { Id = 130, Text = "Randy Rhoads", IsCorrect = true },
//                 new Answer { Id = 131, Text = "Zakk Wylde", IsCorrect = false },
//                 new Answer { Id = 132, Text = "Brad Gillis", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 34,
//             CategoryId = 6,
//             Question = "Which band had hits with 'Round and Round' and 'Lay It Down'?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 133, Text = "Quiet Riot", IsCorrect = false },
//                 new Answer { Id = 134, Text = "Ratt", IsCorrect = true },
//                 new Answer { Id = 135, Text = "Twisted Sister", IsCorrect = false },
//                 new Answer { Id = 136, Text = "Warrant", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         },
//         new QuestionCard
//         {
//             Id = 35,
//             CategoryId = 6,
//             Question = "What was the first heavy metal video to be played on MTV?",
//             Answers = new List<Answer>
//             {
//                 new Answer { Id = 137, Text = "Iron Man by Black Sabbath", IsCorrect = false },
//                 new Answer { Id = 138, Text = "Breaking the Law by Judas Priest", IsCorrect = true },
//                 new Answer { Id = 139, Text = "Ace of Spades by Motorhead", IsCorrect = false },
//                 new Answer { Id = 140, Text = "Run to the Hills by Iron Maiden", IsCorrect = false }
//             },
//             CorrectAnswerIndex = 1
//         }
//     };

//     public static List<QuestionCard> GetQuestionsByCategory(int categoryId)
//     {
//         return Questions.Where(q => q.CategoryId == categoryId).ToList();
//     }

//     public static QuestionCard? GetQuestionById(int questionId)
//     {
//         return Questions.FirstOrDefault(q => q.Id == questionId);
//     }

//     public static List<QuestionCard> GetAllQuestions()
//     {
//         return Questions;
//     }

//     public static QuestionCard? GetRandomQuestionFromCategory(int categoryId, List<int> excludeQuestionIds)
//     {
//         var availableQuestions = Questions
//             .Where(q => q.CategoryId == categoryId && !excludeQuestionIds.Contains(q.Id))
//             .ToList();

//         if (availableQuestions.Count == 0)
//             return null;

//         var random = new Random();
//         return availableQuestions[random.Next(availableQuestions.Count)];
//     }
// } 