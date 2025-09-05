# Database Setup Instructions for Rock Rivals

## Overview
This document provides step-by-step instructions for setting up the database for the Rock Rivals trivia game using Entity Framework Core.

## Prerequisites
- .NET 8.0 SDK
- SQL Server (LocalDB, Express, or Full)
- Visual Studio 2022 or VS Code

## Step 1: Install Entity Framework Tools

Open a terminal in the backend project directory and run:

```bash
dotnet tool install --global dotnet-ef
```

## Step 2: Update Connection String

Edit `appsettings.json` in the backend project and update the connection string:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=YOUR_SERVER;Database=RockRivals;Trusted_Connection=true;MultipleActiveResultSets=true"
  }
}
```

**Common connection string examples:**

- **LocalDB:** `Server=(localdb)\\mssqllocaldb;Database=RockRivals;Trusted_Connection=true;MultipleActiveResultSets=true`
- **SQL Server Express:** `Server=.\\SQLEXPRESS;Database=RockRivals;Trusted_Connection=true;MultipleActiveResultSets=true`
- **SQL Server with credentials:** `Server=YOUR_SERVER;Database=RockRivals;User Id=YOUR_USER;Password=YOUR_PASSWORD;MultipleActiveResultSets=true`

## Step 3: Create Initial Migration

Run the following command to create the initial migration:

```bash
dotnet ef migrations add InitialCreate
```

This will create a `Migrations` folder with the initial database schema.

## Step 4: Update Database

Apply the migration to create the database:

```bash
dotnet ef database update
```

## Step 5: Seed Sample Data (Optional)

Run the SQL script `Database_Schema.sql` to insert sample categories and questions:

```bash
# Using sqlcmd
sqlcmd -S (localdb)\mssqllocaldb -d RockRivals -i Database_Schema.sql

# Or use SQL Server Management Studio to run the script
```

## Step 6: Verify Setup

1. Build the project:
   ```bash
   dotnet build
   ```

2. Run the application:
   ```bash
   dotnet run
   ```

3. Test the API endpoints:
   - `GET /api/category` - Should return categories
   - `GET /api/category/1/questions` - Should return questions for category 1

## Entity Framework Commands Reference

### Create Migration
```bash
dotnet ef migrations add MigrationName
```

### Update Database
```bash
dotnet ef database update
```

### Remove Last Migration
```bash
dotnet ef migrations remove
```

### Generate SQL Script
```bash
dotnet ef migrations script
```

### Drop Database
```bash
dotnet ef database drop
```

## Database Schema Overview

### Tables Created:
1. **Categories** - Question categories
2. **QuestionCards** - Individual questions
3. **Answers** - Answer options for questions
4. **GameRooms** - Game sessions
5. **Players** - Players in games
6. **GameStates** - Current game state

### Key Features:
- **Relationships:** Proper foreign key constraints
- **Indexes:** Performance optimization
- **Constraints:** Data validation rules
- **JSON Storage:** Complex data stored as JSON strings
- **Cascade Deletes:** Automatic cleanup

## Troubleshooting

### Common Issues:

1. **Connection String Error:**
   - Verify SQL Server is running
   - Check connection string format
   - Ensure database permissions

2. **Migration Errors:**
   - Delete `Migrations` folder and recreate
   - Check for conflicting migrations
   - Verify entity configurations

3. **Build Errors:**
   - Restore NuGet packages: `dotnet restore`
   - Clean and rebuild: `dotnet clean && dotnet build`

4. **Database Not Found:**
   - Create database manually if needed
   - Check SQL Server instance name
   - Verify authentication method

### Useful Commands:

```bash
# Restore packages
dotnet restore

# Clean build
dotnet clean
dotnet build

# Check EF tools
dotnet ef --version

# List migrations
dotnet ef migrations list
```

## Next Steps

After database setup:

1. **Update Services:** Modify existing services to use Entity Framework instead of in-memory storage
2. **Add Repositories:** Create repository pattern for data access
3. **Implement Caching:** Add caching for frequently accessed data
4. **Add Logging:** Implement database operation logging
5. **Performance Tuning:** Monitor and optimize database queries

## Production Considerations

1. **Connection Pooling:** Configure appropriate connection pool size
2. **Backup Strategy:** Implement regular database backups
3. **Monitoring:** Add database performance monitoring
4. **Security:** Use encrypted connections and proper authentication
5. **Scaling:** Consider read replicas for high-traffic scenarios
