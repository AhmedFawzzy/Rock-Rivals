# Data Seeding Documentation

## Overview
This document explains how to seed the static data from the Rock Rivals BackEnd project into the database, including the schema differences and mapping strategies.

## Schema Differences

### 1. Category Schema Mapping

**Static Data Structure** (`CategoriesData.cs`):
```csharp
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public List<QuestionCard> QuestionCards { get; set; }
}
```

**Database Schema** (`RockRivalsCategory`):
```csharp
public class RockRivalsCategory
{
    public int Id { get; set; }
    public int Serial { get; set; }
    public string Title { get; set; }           // ← Maps from Name
    public string? Description { get; set; }
    public int IsActive { get; set; }           // ← Always set to 1
    public int? ParentId { get; set; }          // ← Always null
    public int IsEnabled { get; set; }          // ← Always set to 1
    public DateTime EntryDate { get; set; }     // ← Current timestamp
    public string EntryUser { get; set; }       // ← "System"
    public DateTime EntryDateUtc { get; set; }  // ← Current UTC timestamp
    // ... other fields
}
```

**Mapping Strategy**:
- `Name` → `Title`
- `Description` → `Description` (direct mapping)
- `Id` → `Id` and `Serial` (same value)
- All other fields set to default values

### 2. Question Schema Mapping

**Static Data Structure** (`QuestionsData.cs`):
```csharp
public class QuestionCard
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Question { get; set; }
    public List<Answer> Answers { get; set; }
    public int CorrectAnswerIndex { get; set; }
    public bool IsUsed { get; set; }
    public int Points { get; set; }
}
```

**Database Schema** (`RockRivalsQuestion`):
```csharp
public class RockRivalsQuestion
{
    public int Id { get; set; }
    public int Serial { get; set; }
    public int CategoryId { get; set; }
    public string Title { get; set; }           // ← Maps from Question
    public int? Points { get; set; }            // ← Direct mapping
    public string CorrectAnswer { get; set; }   // ← Extracted from Answers
    public int DifficultyLevel { get; set; }    // ← Always set to 1
    public int IsActive { get; set; }           // ← Always set to 1
    public DateTime EntryDate { get; set; }     // ← Current timestamp
    public string EntryUser { get; set; }       // ← "System"
    public DateTime EntryDateUtc { get; set; }  // ← Current UTC timestamp
    // ... other fields
}
```

**Mapping Strategy**:
- `Question` → `Title`
- `CategoryId` → `CategoryId` (direct mapping)
- `Points` → `Points` (direct mapping)
- `CorrectAnswer` → Extracted from the `Answer` with `IsCorrect = true`
- `Id` → `Id` and `Serial` (same value)
- All other fields set to default values

### 3. Answer Schema Mapping

**Static Data Structure** (`Answer`):
```csharp
public class Answer
{
    public int Id { get; set; }
    public string Text { get; set; }
    public bool IsCorrect { get; set; }
}
```

**Database Schema** (`RockRivalsQuestionOption`):
```csharp
public class RockRivalsQuestionOption
{
    public int Id { get; set; }
    public int Serial { get; set; }
    public int QuestionId { get; set; }
    public string OptionText { get; set; }      // ← Maps from Text
    public int IsCorrect { get; set; }          // ← Maps from IsCorrect (bool→int)
    public int OptionOrder { get; set; }        // ← Generated order (1,2,3,4)
}
```

**Mapping Strategy**:
- `Text` → `OptionText`
- `IsCorrect` → `IsCorrect` (converted from bool to int: true=1, false=0)
- `QuestionId` → Set to the parent question's ID
- `OptionOrder` → Generated sequentially (1, 2, 3, 4)
- `Serial` → Uses the original `Id` from static data

## Data Seeding Process

### 1. Service Architecture

**DataSeedingService**: Main service that handles the seeding logic
- `SeedAllDataAsync()` - Seeds everything in the correct order
- `SeedCategoriesAsync()` - Seeds only categories
- `SeedQuestionsAsync()` - Seeds questions and their options
- `IsDataSeededAsync()` - Checks if data is already seeded

**DataSeedingController**: REST API endpoints for triggering seeding
- `POST /api/dataseeding/seed-all` - Seed all data
- `POST /api/dataseeding/seed-categories` - Seed only categories
- `POST /api/dataseeding/seed-questions` - Seed only questions
- `GET /api/dataseeding/status` - Check seeding status

### 2. Seeding Order

1. **Categories First**: Categories must be seeded before questions
2. **Questions Second**: Questions reference categories by ID
3. **Options Last**: Options reference questions by ID

### 3. Data Validation

The seeding process includes validation to:
- Check if data is already seeded (prevents duplicates)
- Verify the correct number of records are created
- Handle errors gracefully with proper logging

## Usage Instructions

### 1. Check Seeding Status
```bash
GET https://localhost:7298/api/dataseeding/status
```

### 2. Seed All Data
```bash
POST https://localhost:7298/api/dataseeding/seed-all
```

### 3. Seed Categories Only
```bash
POST https://localhost:7298/api/dataseeding/seed-categories
```

### 4. Seed Questions Only
```bash
POST https://localhost:7298/api/dataseeding/seed-questions
```

## Expected Data Counts

After successful seeding, you should have:

- **Categories**: 6 records
- **Questions**: 36 records
- **Question Options**: 144 records (4 per question)

## Error Handling

### Common Issues

1. **Database Connection**: Ensure the database is accessible
2. **Duplicate Data**: The service checks for existing data and skips if found
3. **Schema Mismatch**: Verify the database schema matches the entity models
4. **Permission Issues**: Ensure the database user has INSERT permissions

### Logging

All seeding operations are logged with:
- Information level for successful operations
- Warning level for skipped operations
- Error level for failures

## Migration Strategy

### Phase 1: Data Seeding
1. Seed static data to database
2. Verify data integrity
3. Test application functionality

### Phase 2: Service Migration
1. Update services to use database instead of static data
2. Implement caching for performance
3. Add data validation

### Phase 3: Static Data Removal
1. Remove static data files
2. Update service dependencies
3. Clean up unused code

## Data Integrity

### ID Preservation
- Original IDs from static data are preserved in the database
- This ensures compatibility with existing game logic
- No changes needed to client-side code

### Relationship Integrity
- Foreign key relationships are maintained
- Category-Question relationships preserved
- Question-Option relationships preserved

### Data Consistency
- All required fields are populated
- Default values applied where appropriate
- Timestamps set to current time

## Testing

### Verification Steps
1. Check seeding status endpoint
2. Verify category count (6)
3. Verify question count (36)
4. Verify option count (144)
5. Test question retrieval by category
6. Test random question selection

### Sample Verification Queries
```sql
-- Check categories
SELECT COUNT(*) FROM Rock_Rivals_Categories WHERE is_active = 1;

-- Check questions
SELECT COUNT(*) FROM Rock_Rivals_Questions WHERE is_active = 1;

-- Check options
SELECT COUNT(*) FROM Rock_Rivals_Questions_Options;

-- Check questions per category
SELECT c.title, COUNT(q.id) as question_count
FROM Rock_Rivals_Categories c
LEFT JOIN Rock_Rivals_Questions q ON c.id = q.category_id
WHERE c.is_active = 1
GROUP BY c.id, c.title;
```

## Security Considerations

### API Security
- Seeding endpoints should be protected in production
- Consider adding authentication/authorization
- Limit access to admin users only

### Data Validation
- Input validation on seeding parameters
- Sanitization of user-provided data
- Protection against SQL injection (handled by repository)

## Performance Considerations

### Batch Operations
- Consider implementing batch inserts for large datasets
- Use transactions for data consistency
- Implement retry logic for failed operations

### Caching
- Cache frequently accessed data
- Implement cache invalidation strategies
- Monitor memory usage

## Troubleshooting

### Common Problems

1. **"Data already seeded"**: Normal behavior, data exists
2. **"Database connection failed"**: Check connection string
3. **"Permission denied"**: Check database user permissions
4. **"Schema mismatch"**: Verify entity models match database

### Debug Steps
1. Check application logs
2. Verify database connectivity
3. Test individual seeding operations
4. Verify database schema
5. Check data counts manually
