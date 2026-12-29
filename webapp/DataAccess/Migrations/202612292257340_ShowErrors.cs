namespace K9.DataAccessLayer.Database
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class ShowErrors : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.SystemSetting", "IsDisplayDetailedErrorsForSystemAccount", c => c.Boolean(nullable: false));
        }
        
        public override void Down()
        {
            DropColumn("dbo.SystemSetting", "IsDisplayDetailedErrorsForSystemAccount");
        }
    }
}
