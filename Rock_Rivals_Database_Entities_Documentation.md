# Rock Rivals Database Entities Documentation

## Overview
This document describes the database entities for the Rock Rivals trivia game based on the actual database schema from `script.sql`. The application uses SQL Client (ADO.NET) for data access instead of Entity Framework Core.

## Database Connection
- **Database Name**: `OnlineGame3_DB`
- **Connection String**: `Server=(localdb)\mssqllocaldb;Database=OnlineGame3_DB;Trusted_Connection=true;MultipleActiveResultSets=true`

## Entity Models

### 1. RockRivalsActiveGame
**Table**: `Rock_Rivals_Active_Games`

Represents active game sessions.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| Code | string | Game room code (max 10 chars) | code |
| Title | string | Game title (max 255 chars) | title |
| Type | int | Game type | type |
| CurrentState | int | Current game state | current_state |
| CreatorPlayerId | int | ID of the game creator | creator_player_id |
| StartTimerSeconds | int | Start timer duration | start_timer_seconds |
| QuestionTimerSeconds | int | Question timer duration | question_timer_seconds |
| AnswerTimerSeconds | int | Answer timer duration | answer_timer_seconds |
| MessageDisplaySeconds | int | Message display duration | message_display_seconds |
| IpAddress | string? | Creator's IP address | ip_address |
| IsActive | int | Active status (0/1) | is_active |
| IsCompleted | int | Completion status (0/1) | is_completed |
| StartedAt | DateTime? | Game start time | started_at |
| CompletedAt | DateTime? | Game completion time | completed_at |
| EntryDate | DateTime | Creation date | entry_date |
| UpdateDate | DateTime? | Last update date | update_date |
| EntryDateUtc | DateTime | UTC creation date | entry_date_utc |
| UpdateDateUtc | DateTime? | UTC last update date | update_date_utc |

### 2. RockRivalsActiveGamePlayer
**Table**: `Rock_Rivals_Active_Game_Players`

Represents players in active games.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| GameId | int | Foreign key to ActiveGame | game_id |
| PlayerId | int | Player identifier | player_id |
| JoinOrder | int | Player join order | join_order |
| PlayerStatus | int | Player status | player_status |
| Points | int | Player score | points |
| QuestionsAnswered | int | Questions answered count | questions_answered |
| CorrectAnswers | int | Correct answers count | correct_answers |
| IsCurrentTurn | int | Current turn indicator (0/1) | is_current_turn |
| JoinedDate | DateTime | Join date | joined_date |
| LeftDate | DateTime? | Leave date | left_date |
| PlayerName | string? | Player display name | player_name |

### 3. RockRivalsActiveGameCategory
**Table**: `Rock_Rivals_Active_Game_Categories`

Links games to categories.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| GameId | int | Foreign key to ActiveGame | game_id |
| CategoryId | int | Foreign key to Category | category_id |

### 4. RockRivalsActiveGameQuestion
**Table**: `Rock_Rivals_Active_Game_Questions`

Tracks questions used in games.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| GameId | int | Foreign key to ActiveGame | game_id |
| QuestionId | int | Foreign key to Question | question_id |
| IsSelected | int | Selection status (0/1) | is_selected |
| SelectedByPlayerId | int? | Player who selected | selected_by_player_id |
| SelectedDate | DateTime? | Selection date | selected_date |

### 5. RockRivalsCategory
**Table**: `Rock_Rivals_Categories`

Question categories.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| Title | string | Category title (max 255 chars) | title |
| Description | string? | Category description | description |
| IsActive | int | Active status (0/1) | is_active |
| ParentId | int? | Parent category ID | parent_id |
| IsEnabled | int | Enabled status (0/1) | is_enabled |
| EntryDate | DateTime | Creation date | entry_date |
| EntryUser | string | Creator user (max 128 chars) | entry_user |
| UpdateDate | DateTime? | Last update date | update_date |
| UpdateUser | string? | Last updater (max 128 chars) | update_user |
| EntryDateUtc | DateTime | UTC creation date | entry_date_utc |
| UpdateDateUtc | DateTime? | UTC last update date | update_date_utc |

### 6. RockRivalsQuestion
**Table**: `Rock_Rivals_Questions`

Individual questions.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| CategoryId | int | Foreign key to Category | category_id |
| Title | string | Question text (max 255 chars) | title |
| Points | int? | Question points | points |
| CorrectAnswer | string | Correct answer (max 255 chars) | correct_answer |
| DifficultyLevel | int | Difficulty level | difficulty_level |
| IsActive | int | Active status (0/1) | is_active |
| EntryDate | DateTime | Creation date | entry_date |
| EntryUser | string | Creator user (max 50 chars) | entry_user |
| UpdateDate | DateTime? | Last update date | update_date |
| UpdateUser | string? | Last updater (max 50 chars) | update_user |
| EntryDateUtc | DateTime | UTC creation date | entry_date_utc |
| UpdateDateUtc | DateTime? | UTC last update date | update_date_utc |

### 7. RockRivalsQuestionOption
**Table**: `Rock_Rivals_Questions_Options`

Answer options for questions.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| QuestionId | int | Foreign key to Question | question_id |
| OptionText | string | Option text (max 500 chars) | option_text |
| IsCorrect | int | Correct answer indicator (0/1) | is_correct |
| OptionOrder | int | Display order | option_order |

### 8. RockRivalsGameState
**Table**: `Rock_Rivals_Game_States`

Game state definitions.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| Title | string | State title (max 100 chars) | title |
| Description | string? | State description | description |
| IsActive | int | Active status (0/1) | is_active |
| EntryDate | DateTime | Creation date | entry_date |
| EntryUser | string | Creator user (max 50 chars) | entry_user |
| UpdateDate | DateTime? | Last update date | update_date |
| UpdateUser | string? | Last updater (max 50 chars) | update_user |
| EntryDateUtc | DateTime | UTC creation date | entry_date_utc |
| UpdateDateUtc | DateTime? | UTC last update date | update_date_utc |

### 9. RockRivalsGamePlayerAnswer
**Table**: `Rock_Rivals_Game_Players_Answers`

Player answers to questions.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| GameId | int | Foreign key to ActiveGame | game_id |
| PlayerId | int | Player identifier | player_id |
| QuestionId | int | Foreign key to Question | question_id |
| SelectedOptionId | int? | Selected option ID | selected_option_id |
| IsCorrect | int | Correct answer indicator (0/1) | is_correct |
| Points | int | Points earned | points |
| TimeTakenSeconds | int | Time taken to answer | time_taken_seconds |
| AnswerDate | DateTime | Answer submission date | answer_date |

### 10. RockRivalsGameRound
**Table**: `Rock_Rivals_Game_Rounds`

Game rounds information.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| GameId | int? | Foreign key to ActiveGame | game_id |
| Points | int? | Round points | points |
| IsAnswered | int? | Answer status (0/1) | is_answered |
| IsCorrect | int? | Correct answer status (0/1) | is_correct |
| TurnPlayerId | int? | Current turn player | turn_player_id |
| NextPlayerId | int? | Next turn player | next_player_id |
| CreatedAt | DateTime? | Round creation date | CreatedAt |

### 11. RockRivalsGameActionLog
**Table**: `Rock_Rivals_Game_Action_Logs`

Game action logging.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| GameId | int? | Foreign key to ActiveGame | game_id |
| Action | string | Action name (max 128 chars) | Action |
| Details | string | Action details (max 265 chars) | Details |
| CreatedAt | DateTime? | Action timestamp | CreatedAt |

### 12. RockRivalsTimerSummary
**Table**: `Rock_Rivals_Timer_Summary`

Timer configurations.

| Property | Type | Description | Database Column |
|----------|------|-------------|-----------------|
| Id | int | Primary key | id |
| Serial | int | Auto-increment serial | serial |
| StateId | int | Foreign key to GameState | state_id |
| TimerType | string | Timer type (max 50 chars) | timer_type |
| Duration | int | Timer duration in seconds | duration |
| TimeoutAction | string | Action on timeout (max 100 chars) | timeout_action |
| IsActive | int | Active status (0/1) | is_active |
| EntryDate | DateTime | Creation date | entry_date |
| EntryUser | string | Creator user (max 50 chars) | entry_user |
| UpdateDate | DateTime? | Last update date | update_date |
| UpdateUser | string? | Last updater (max 50 chars) | update_user |
| EntryDateUtc | DateTime | UTC creation date | entry_date_utc |
| UpdateDateUtc | DateTime? | UTC last update date | update_date_utc |

## Services

### DatabaseService
Provides low-level database access using SQL Client.

**Methods:**
- `ExecuteQueryAsync()` - Execute SELECT queries
- `ExecuteNonQueryAsync()` - Execute INSERT/UPDATE/DELETE commands
- `ExecuteScalarAsync()` - Execute queries returning single value
- `ExecuteStoredProcedureAsync()` - Execute stored procedures

### RockRivalsRepository
High-level repository pattern implementation using stored procedures.

**Key Features:**
- Uses stored procedures from `script.sql`
- Provides CRUD operations for all entities
- Handles parameter mapping and result conversion
- Supports both stored procedures and direct SQL queries

## Stored Procedures Used

The repository uses the following stored procedures from the script:

1. **Rock_Rivals_Manage_Active_Game** - Active game management
2. **Rock_Rivals_Manage_Active_Game_Players** - Game player management
3. **Rock_Rivals_Manage_Active_Game_Categories** - Game category management
4. **Rock_Rivals_Manage_Active_Game_Questions** - Game question management
5. **Rock_Rivals_Manage_Categories** - Category management
6. **Rock_Rivals_Manage_Questions** - Question management
7. **Rock_Rivals_Manage_Question_Options** - Question option management
8. **Rock_Rivals_Manage_Game_Player_Answers** - Player answer management
9. **Rock_Rivals_Manage_Game_Rounds** - Game round management

## Usage Example

```csharp
// Inject the repository
public class GameController : ControllerBase
{
    private readonly IRockRivalsRepository _repository;

    public GameController(IRockRivalsRepository repository)
    {
        _repository = repository;
    }

    // Get all active games
    public async Task<IActionResult> GetActiveGames()
    {
        var games = await _repository.GetActiveGamesAsync();
        return Ok(games);
    }

    // Create a new game
    public async Task<IActionResult> CreateGame(RockRivalsActiveGame game)
    {
        var gameId = await _repository.CreateActiveGameAsync(game);
        return Ok(new { Id = gameId });
    }
}
```

## Configuration

Add the following to `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=OnlineGame3_DB;Trusted_Connection=true;MultipleActiveResultSets=true"
  }
}
```

Register services in `Program.cs`:

```csharp
builder.Services.AddScoped<IDatabaseService, DatabaseService>();
builder.Services.AddScoped<IRockRivalsRepository, RockRivalsRepository>();
```

## Dependencies

- `System.Data.SqlClient` (v4.8.6) - SQL Server client library
- ASP.NET Core 8.0
- Microsoft.Extensions.Configuration

## Notes

1. **Integer Booleans**: The database uses integers (0/1) for boolean fields instead of bit types
2. **Serial Fields**: Each table has a `serial` field for auto-increment
3. **UTC Dates**: All tables include both local and UTC date fields
4. **User Tracking**: Most tables track entry and update users
5. **Stored Procedures**: The system heavily relies on stored procedures for data access
6. **Nullable Fields**: Many fields are nullable to accommodate optional data
