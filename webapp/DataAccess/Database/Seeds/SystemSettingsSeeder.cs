using K9.DataAccessLayer.Models;
using System;
using System.Data.Entity;
using System.Linq;

namespace K9.DataAccessLayer.Database.Seeds
{
    public static class SystemSettingsSeeder
    {
        public static void Seed(DbContext context)
        {
            AddIfMissing(context, new SystemSetting
            {
                Name = Guid.NewGuid().ToString(),
                IsPausedEmailJobQueue = false,
                IsSendMembershipUpgradeReminders = false
            });

            context.SaveChanges();
        }

        private static void AddIfMissing(DbContext context, SystemSetting setting)
        {
            var entity = context.Set<SystemSetting>().FirstOrDefault();
            if (entity == null)
            {
                context.Set<SystemSetting>().Add(setting);
            }
        }
    }
}
