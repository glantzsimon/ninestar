namespace K9.DataAccessLayer.Database
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class EmailQueueRetryAttempts : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.EmailQueueItem", "FailedAttemptCount", c => c.Int(nullable: false));
        }
        
        public override void Down()
        {
            DropColumn("dbo.EmailQueueItem", "FailedAttemptCount");
        }
    }
}
