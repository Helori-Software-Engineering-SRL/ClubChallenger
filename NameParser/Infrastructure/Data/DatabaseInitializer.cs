using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NameParser.Infrastructure.Data.Models;

namespace NameParser.Infrastructure.Data
{
    public static class DatabaseInitializer
    {
        private static bool _initialized = false;
        private static readonly object _lock = new object();

        public static void Initialize()
        {
            if (_initialized)
                return;

            lock (_lock)
            {
                if (_initialized)
                    return;

                using (var context = new RaceManagementContext())
                {
                    try
                    {
                        // Ensure the database is created
                        context.Database.EnsureCreated();

                        // Apply custom migrations
                        ApplyCustomMigrations(context);

                        _initialized = true;
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Database initialization error: {ex.Message}");
                        throw;
                    }
                }
            }
        }

        private static void ApplyCustomMigrations(RaceManagementContext context)
        {
            try
            {
                // Check if new columns exist, if not add them
                var connection = context.Database.GetDbConnection();
                connection.Open();

                using (var command = connection.CreateCommand())
                {
                    // Check for Sex column
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Classifications]') 
                            AND name = 'Sex'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Classifications] ADD [Sex] NVARCHAR(1) NULL;
                            PRINT 'Sex column added';
                        END";
                    command.ExecuteNonQuery();

                    // Check for PositionBySex column
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Classifications]') 
                            AND name = 'PositionBySex'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Classifications] ADD [PositionBySex] INT NULL;
                            PRINT 'PositionBySex column added';
                        END";
                    command.ExecuteNonQuery();

                    // Check for AgeCategory column
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Classifications]') 
                            AND name = 'AgeCategory'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Classifications] ADD [AgeCategory] NVARCHAR(50) NULL;
                            PRINT 'AgeCategory column added';
                        END";
                    command.ExecuteNonQuery();

                    // Check for PositionByCategory column
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Classifications]') 
                            AND name = 'PositionByCategory'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Classifications] ADD [PositionByCategory] INT NULL;
                            PRINT 'PositionByCategory column added';
                        END";
                    command.ExecuteNonQuery();

                    // Check for IsChallenger column
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Classifications]') 
                            AND name = 'IsChallenger'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Classifications] ADD [IsChallenger] BIT NOT NULL DEFAULT 0;
                            PRINT 'IsChallenger column added';
                        END";
                    command.ExecuteNonQuery();

                    // Create indexes if they don't exist
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.indexes 
                            WHERE name = 'IX_Classifications_Sex_PositionBySex' 
                            AND object_id = OBJECT_ID(N'[dbo].[Classifications]')
                        )
                        BEGIN
                            CREATE NONCLUSTERED INDEX [IX_Classifications_Sex_PositionBySex]
                            ON [dbo].[Classifications] ([Sex] ASC, [PositionBySex] ASC);
                            PRINT 'Index IX_Classifications_Sex_PositionBySex created';
                        END";
                    command.ExecuteNonQuery();

                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.indexes 
                            WHERE name = 'IX_Classifications_AgeCategory_PositionByCategory' 
                            AND object_id = OBJECT_ID(N'[dbo].[Classifications]')
                        )
                        BEGIN
                            CREATE NONCLUSTERED INDEX [IX_Classifications_AgeCategory_PositionByCategory]
                            ON [dbo].[Classifications] ([AgeCategory] ASC, [PositionByCategory] ASC);
                            PRINT 'Index IX_Classifications_AgeCategory_PositionByCategory created';
                        END";
                    command.ExecuteNonQuery();

                    // Check for FileContent column in Races table
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Races]') 
                            AND name = 'FileContent'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Races] ADD [FileContent] VARBINARY(MAX) NULL;
                            PRINT 'FileContent column added to Races table';
                        END";
                    command.ExecuteNonQuery();

                    // Check for FileName column in Races table
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Races]') 
                            AND name = 'FileName'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Races] ADD [FileName] NVARCHAR(255) NULL;
                            PRINT 'FileName column added to Races table';
                        END";
                    command.ExecuteNonQuery();

                    // Check for FileExtension column in Races table
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Races]') 
                            AND name = 'FileExtension'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Races] ADD [FileExtension] NVARCHAR(10) NULL;
                            PRINT 'FileExtension column added to Races table';
                        END";
                    command.ExecuteNonQuery();

                    // Update unique index from (Year, RaceNumber) to (Year, RaceNumber, DistanceKm)
                    // This allows multiple races with same year/number but different distances
                    command.CommandText = @"
                        IF EXISTS (
                            SELECT * FROM sys.indexes 
                            WHERE name = 'IX_Races_Year_RaceNumber' 
                            AND object_id = OBJECT_ID(N'[dbo].[Races]')
                        )
                        BEGIN
                            DROP INDEX [IX_Races_Year_RaceNumber] ON [dbo].[Races];
                            PRINT 'Old index IX_Races_Year_RaceNumber dropped';
                        END

                        IF NOT EXISTS (
                            SELECT * FROM sys.indexes 
                            WHERE name = 'IX_Races_Year_RaceNumber_DistanceKm' 
                            AND object_id = OBJECT_ID(N'[dbo].[Races]')
                        )
                        BEGIN
                            CREATE UNIQUE NONCLUSTERED INDEX [IX_Races_Year_RaceNumber_DistanceKm]
                            ON [dbo].[Races] ([Year] ASC, [RaceNumber] ASC, [DistanceKm] ASC);
                            PRINT 'New index IX_Races_Year_RaceNumber_DistanceKm created';
                        END";
                    command.ExecuteNonQuery();

                    // Add RaceEventId column to Races table
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.columns 
                            WHERE object_id = OBJECT_ID(N'[dbo].[Races]') 
                            AND name = 'RaceEventId'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[Races] ADD [RaceEventId] INT NULL;
                            PRINT 'RaceEventId column added to Races table';
                        END";
                    command.ExecuteNonQuery();

                    // Create RaceEvents table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RaceEvents]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[RaceEvents] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [Name] NVARCHAR(200) NOT NULL,
                                [EventDate] DATETIME2(7) NOT NULL,
                                [Location] NVARCHAR(200) NULL,
                                [WebsiteUrl] NVARCHAR(500) NULL,
                                [Description] NVARCHAR(2000) NULL,
                                [CreatedDate] DATETIME2(7) NOT NULL,
                                [ModifiedDate] DATETIME2(7) NULL
                            );
                            PRINT 'RaceEvents table created';
                        END";
                    command.ExecuteNonQuery();

                    // Create Challenges table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Challenges]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[Challenges] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [Name] NVARCHAR(200) NOT NULL,
                                [Description] NVARCHAR(1000) NULL,
                                [Year] INT NOT NULL,
                                [StartDate] DATETIME2(7) NULL,
                                [EndDate] DATETIME2(7) NULL,
                                [CreatedDate] DATETIME2(7) NOT NULL,
                                [ModifiedDate] DATETIME2(7) NULL
                            );
                            PRINT 'Challenges table created';
                        END";
                    command.ExecuteNonQuery();

                    // Create ChallengeRaceEvents table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[ChallengeRaceEvents]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[ChallengeRaceEvents] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [ChallengeId] INT NOT NULL,
                                [RaceEventId] INT NOT NULL,
                                [DisplayOrder] INT NOT NULL,
                                CONSTRAINT [FK_ChallengeRaceEvents_Challenges_ChallengeId] 
                                    FOREIGN KEY ([ChallengeId]) REFERENCES [dbo].[Challenges] ([Id]) ON DELETE CASCADE,
                                CONSTRAINT [FK_ChallengeRaceEvents_RaceEvents_RaceEventId] 
                                    FOREIGN KEY ([RaceEventId]) REFERENCES [dbo].[RaceEvents] ([Id]) ON DELETE CASCADE
                            );
                            PRINT 'ChallengeRaceEvents table created';
                        END";
                    command.ExecuteNonQuery();

                    // Create unique index on ChallengeRaceEvents if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.indexes 
                            WHERE name = 'IX_ChallengeRaceEvents_ChallengeId_RaceEventId' 
                            AND object_id = OBJECT_ID(N'[dbo].[ChallengeRaceEvents]')
                        )
                        BEGIN
                            CREATE UNIQUE NONCLUSTERED INDEX [IX_ChallengeRaceEvents_ChallengeId_RaceEventId]
                            ON [dbo].[ChallengeRaceEvents] ([ChallengeId] ASC, [RaceEventId] ASC);
                            PRINT 'Unique index on ChallengeRaceEvents created';
                        END";
                    command.ExecuteNonQuery();

                    // Add foreign key from Races to RaceEvents if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.foreign_keys 
                            WHERE name = 'FK_Races_RaceEvents_RaceEventId' 
                            AND parent_object_id = OBJECT_ID(N'[dbo].[Races]')
                        )
                        AND EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Races]') AND name = 'RaceEventId')
                        AND EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RaceEvents]') AND type in (N'U'))
                        BEGIN
                            ALTER TABLE [dbo].[Races]
                            ADD CONSTRAINT [FK_Races_RaceEvents_RaceEventId] 
                                FOREIGN KEY ([RaceEventId]) REFERENCES [dbo].[RaceEvents] ([Id]) ON DELETE SET NULL;
                            PRINT 'Foreign key from Races to RaceEvents created';
                        END";
                    command.ExecuteNonQuery();

                    // Create RaceEventDistances table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RaceEventDistances]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[RaceEventDistances] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [RaceEventId] INT NOT NULL,
                                [DistanceKm] DECIMAL(10,3) NOT NULL,
                                CONSTRAINT [FK_RaceEventDistances_RaceEvents_RaceEventId] 
                                    FOREIGN KEY ([RaceEventId]) REFERENCES [dbo].[RaceEvents] ([Id]) ON DELETE CASCADE
                            );
                            PRINT 'RaceEventDistances table created';
                        END";
                    command.ExecuteNonQuery();

                    // Create unique index on RaceEventDistances if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.indexes 
                            WHERE name = 'IX_RaceEventDistances_RaceEventId_DistanceKm' 
                            AND object_id = OBJECT_ID(N'[dbo].[RaceEventDistances]')
                        )
                        BEGIN
                            CREATE UNIQUE NONCLUSTERED INDEX [IX_RaceEventDistances_RaceEventId_DistanceKm]
                            ON [dbo].[RaceEventDistances] ([RaceEventId] ASC, [DistanceKm] ASC);
                            PRINT 'Unique index on RaceEventDistances created';
                        END";
                    command.ExecuteNonQuery();

                    // Create unique index on Classifications to allow duplicate names with different positions
                    command.CommandText = @"
                        IF NOT EXISTS (
                            SELECT * FROM sys.indexes 
                            WHERE name = 'IX_Classifications_RaceId_MemberFirstName_MemberLastName_Position' 
                            AND object_id = OBJECT_ID(N'[dbo].[Classifications]')
                        )
                        BEGIN
                            -- Use filtered index to handle NULL positions
                            CREATE UNIQUE NONCLUSTERED INDEX [IX_Classifications_RaceId_MemberFirstName_MemberLastName_Position]
                            ON [dbo].[Classifications] ([RaceId], [MemberFirstName], [MemberLastName], [Position])
                            WHERE [Position] IS NOT NULL;
                            PRINT 'Unique index IX_Classifications_RaceId_MemberFirstName_MemberLastName_Position created';
                        END";
                    command.ExecuteNonQuery();

                    // Create Members table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Members]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[Members] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [FirstName] NVARCHAR(200) NULL,
                                [LastName] NVARCHAR(200) NOT NULL,
                                [Email] NVARCHAR(400) NULL,
                                [IsMember] BIT NOT NULL DEFAULT 1,
                                [IsChallenger] BIT NOT NULL DEFAULT 0
                            );
                            CREATE NONCLUSTERED INDEX [IX_Members_LastName_FirstName]
                                ON [dbo].[Members] ([LastName] ASC, [FirstName] ASC);
                            PRINT 'Members table created';
                        END";
                    command.ExecuteNonQuery();

                    // Create MemberVmaHistories table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[MemberVmaHistories]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[MemberVmaHistories] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [MemberId] INT NOT NULL,
                                [Vma] FLOAT NOT NULL,
                                [RecordedDate] DATETIME2(7) NOT NULL,
                                [IsExtrapolated] BIT NOT NULL DEFAULT 0,
                                CONSTRAINT [FK_MemberVmaHistories_Members_MemberId]
                                    FOREIGN KEY ([MemberId]) REFERENCES [dbo].[Members] ([Id]) ON DELETE CASCADE
                            );
                            CREATE NONCLUSTERED INDEX [IX_MemberVmaHistories_MemberId]
                                ON [dbo].[MemberVmaHistories] ([MemberId] ASC);
                            PRINT 'MemberVmaHistories table created';
                        END";
                    command.ExecuteNonQuery();

                    // Check for IsExtrapolated column on MemberVmaHistories (added later)
                    command.CommandText = @"
                        IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[MemberVmaHistories]') AND type in (N'U'))
                        AND NOT EXISTS (
                            SELECT * FROM sys.columns
                            WHERE object_id = OBJECT_ID(N'[dbo].[MemberVmaHistories]')
                            AND name = 'IsExtrapolated'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[MemberVmaHistories] ADD [IsExtrapolated] BIT NOT NULL DEFAULT 0;
                            PRINT 'IsExtrapolated column added';
                        END";
                    command.ExecuteNonQuery();

                    // Create VmaExtrapolationLogs table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[VmaExtrapolationLogs]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[VmaExtrapolationLogs] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [MemberFirstName] NVARCHAR(100) NOT NULL,
                                [MemberLastName] NVARCHAR(100) NOT NULL,
                                [CreatedDate] DATETIME2(7) NOT NULL,
                                [Method] NVARCHAR(50) NULL,
                                [CalibrationPointCount] INT NOT NULL DEFAULT 0,
                                [TargetSpeed] FLOAT NULL,
                                [Slope] FLOAT NULL,
                                [Intercept] FLOAT NULL,
                                [PredictedVma] FLOAT NULL,
                                [IsSuccess] BIT NOT NULL DEFAULT 0,
                                [Details] NVARCHAR(1000) NULL,
                                [CreatedBy] NVARCHAR(200) NULL
                            );
                            CREATE NONCLUSTERED INDEX [IX_VmaExtrapolationLogs_Member]
                                ON [dbo].[VmaExtrapolationLogs] ([MemberLastName] ASC, [MemberFirstName] ASC);
                            PRINT 'VmaExtrapolationLogs table created';
                        END";
                    command.ExecuteNonQuery();

                    // Create RecentRaceVmaLogs table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLogs]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[RecentRaceVmaLogs] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [MemberFirstName] NVARCHAR(100) NOT NULL,
                                [MemberLastName] NVARCHAR(100) NOT NULL,
                                [CreatedDate] DATETIME2(7) NOT NULL,
                                [AverageVma] FLOAT NULL,
                                [RaceCount] INT NOT NULL DEFAULT 0,
                                [IsSuccess] BIT NOT NULL DEFAULT 0,
                                [Details] NVARCHAR(MAX) NULL
                            );
                            CREATE NONCLUSTERED INDEX [IX_RecentRaceVmaLogs_Member]
                                ON [dbo].[RecentRaceVmaLogs] ([MemberLastName] ASC, [MemberFirstName] ASC);
                            PRINT 'RecentRaceVmaLogs table created';
                        END";
                    command.ExecuteNonQuery();

                    // Create RecentRaceVmaLines table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLines]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[RecentRaceVmaLines] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [RecentRaceVmaLogId] INT NOT NULL,
                                [RaceId] INT NULL,
                                [RaceName] NVARCHAR(300) NULL,
                                [DistanceKm] INT NULL,
                                [RaceDate] DATETIME2(7) NULL,
                                [Speed] FLOAT NOT NULL,
                                [EstimatedVma] FLOAT NULL,
                                [CalculationDetails] NVARCHAR(1000) NULL,
                                CONSTRAINT [FK_RecentRaceVmaLines_RecentRaceVmaLogs_RecentRaceVmaLogId]
                                    FOREIGN KEY ([RecentRaceVmaLogId]) REFERENCES [dbo].[RecentRaceVmaLogs] ([Id]) ON DELETE CASCADE
                            );
                            CREATE NONCLUSTERED INDEX [IX_RecentRaceVmaLines_RecentRaceVmaLogId]
                                ON [dbo].[RecentRaceVmaLines] ([RecentRaceVmaLogId] ASC);
                            PRINT 'RecentRaceVmaLines table created';
                        END";
                    command.ExecuteNonQuery();

                    // Expand stored explanations and add per-race formula details for existing databases.
                    command.CommandText = @"
                        IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLogs]') AND type in (N'U'))
                        AND EXISTS (
                            SELECT * FROM sys.columns
                            WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLogs]')
                            AND name = 'Details' AND max_length <> -1
                        )
                            ALTER TABLE [dbo].[RecentRaceVmaLogs] ALTER COLUMN [Details] NVARCHAR(MAX) NULL;

                        IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLines]') AND type in (N'U'))
                        AND NOT EXISTS (
                            SELECT * FROM sys.columns
                            WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLines]')
                            AND name = 'CalculationDetails'
                        )
                            ALTER TABLE [dbo].[RecentRaceVmaLines] ADD [CalculationDetails] NVARCHAR(1000) NULL;";
                    command.ExecuteNonQuery();

                    // Add RaceId column to RecentRaceVmaLines for existing databases
                    command.CommandText = @"
                        IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLines]') AND type in (N'U'))
                        AND NOT EXISTS (
                            SELECT * FROM sys.columns
                            WHERE object_id = OBJECT_ID(N'[dbo].[RecentRaceVmaLines]')
                            AND name = 'RaceId'
                        )
                        BEGIN
                            ALTER TABLE [dbo].[RecentRaceVmaLines] ADD [RaceId] INT NULL;
                            PRINT 'RaceId column added to RecentRaceVmaLines';
                        END";
                    command.ExecuteNonQuery();

                    // Create EmailTemplates table if it doesn't exist
                    command.CommandText = @"
                        IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[EmailTemplates]') AND type in (N'U'))
                        BEGIN
                            CREATE TABLE [dbo].[EmailTemplates] (
                                [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                                [Name] NVARCHAR(200) NOT NULL,
                                [Subject] NVARCHAR(500) NULL,
                                [Body] NVARCHAR(MAX) NULL,
                                [CreatedDate] DATETIME2(7) NOT NULL,
                                [UpdatedDate] DATETIME2(7) NOT NULL
                            );
                            CREATE UNIQUE NONCLUSTERED INDEX [IX_EmailTemplates_Name]
                                ON [dbo].[EmailTemplates] ([Name] ASC);
                            PRINT 'EmailTemplates table created';
                        END";
                    command.ExecuteNonQuery();
                }

                connection.Close();

                // Repair mojibake accents on members already stored in the database.
                RepairMemberEncoding(context);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Migration warning: {ex.Message}");
                // Don't throw - allow app to continue if migration fails
            }
        }

        /// <summary>
        /// One-time repair of members already persisted in the database whose
        /// FirstName/LastName/Email contain mojibake (double-encoded UTF-8/Latin-1)
        /// accents. Only rows that actually change are updated, so it is safe to run
        /// on every startup.
        /// </summary>
        private static void RepairMemberEncoding(RaceManagementContext context)
        {
            try
            {
                var members = context.Members.ToList();
                var changed = 0;

                foreach (var member in members)
                {
                    var fixedFirst = FixEncoding(member.FirstName);
                    var fixedLast = FixEncoding(member.LastName);
                    var fixedEmail = FixEncoding(member.Email);

                    if (!string.Equals(fixedFirst, member.FirstName, StringComparison.Ordinal) ||
                        !string.Equals(fixedLast, member.LastName, StringComparison.Ordinal) ||
                        !string.Equals(fixedEmail, member.Email, StringComparison.Ordinal))
                    {
                        member.FirstName = fixedFirst;
                        member.LastName = fixedLast;
                        member.Email = fixedEmail;
                        changed++;
                    }
                }

                if (changed > 0)
                {
                    context.SaveChanges();
                    System.Diagnostics.Debug.WriteLine($"Repaired encoding on {changed} member(s).");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Member encoding repair warning: {ex.Message}");
                // Don't throw - allow app to continue even if the repair fails
            }
        }

        /// <summary>
        /// Repairs mojibake (text originally UTF-8 but decoded as Latin-1, producing
        /// sequences like "Ã©" for "é"). Returns the original value when it is not
        /// mojibake or cannot be safely repaired.
        /// </summary>
        private static string FixEncoding(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            // Only attempt a repair when typical mojibake markers are present.
            if (value.IndexOf('\u00C3') < 0 && value.IndexOf('\u00C2') < 0)
                return value;

            try
            {
                var latin1Bytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(value);
                var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
                return strictUtf8.GetString(latin1Bytes);
            }
            catch (Exception)
            {
                // Not valid UTF-8 after re-encoding: keep the original value.
                return value;
            }
        }

    }
}
