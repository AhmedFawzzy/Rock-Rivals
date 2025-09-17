-- Add image file name field to Rock_Rivals_Categories table
-- This script adds the image_file_name column to store category images

-- Check if the column doesn't exist before adding it
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Rock_Rivals_Categories') AND name = 'image_file_name')
BEGIN
    ALTER TABLE [Rock_Rivals_Categories] 
    ADD [image_file_name] nvarchar(255) NULL;
    
    PRINT 'image_file_name column added to Rock_Rivals_Categories table successfully!';
END
ELSE
BEGIN
    PRINT 'image_file_name column already exists in Rock_Rivals_Categories table.';
END

-- Create index for better performance (optional)
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('Rock_Rivals_Categories') AND name = 'IX_Rock_Rivals_Categories_ImageFileName')
BEGIN
    CREATE INDEX [IX_Rock_Rivals_Categories_ImageFileName] ON [Rock_Rivals_Categories] ([image_file_name]) WHERE [image_file_name] IS NOT NULL;
    PRINT 'Index IX_Rock_Rivals_Categories_ImageFileName created successfully!';
END
ELSE
BEGIN
    PRINT 'Index IX_Rock_Rivals_Categories_ImageFileName already exists.';
END

-- Add some sample image file names to existing categories (optional)
-- You can uncomment and modify these as needed:

-- UPDATE [Rock_Rivals_Categories] SET [image_file_name] = '70s-rock.jpg' WHERE [title] = '70s Rock';
-- UPDATE [Rock_Rivals_Categories] SET [image_file_name] = 'metallica.jpg' WHERE [title] = 'Metallica';
-- UPDATE [Rock_Rivals_Categories] SET [image_file_name] = 'guess-guitar.jpg' WHERE [title] = 'Guess the Guitar';
-- UPDATE [Rock_Rivals_Categories] SET [image_file_name] = 'album-covers.jpg' WHERE [title] = 'Album Covers';
-- UPDATE [Rock_Rivals_Categories] SET [image_file_name] = 'guess-concert.jpg' WHERE [title] = 'Guess the Concert';
-- UPDATE [Rock_Rivals_Categories] SET [image_file_name] = '80s-metal.jpg' WHERE [title] = '80s Metal';

PRINT 'Database schema update completed successfully!';
