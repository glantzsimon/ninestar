using K9.DataAccessLayer.Models;
using K9.SharedLibrary.Models;
using System.Linq;

namespace K9.WebApplication.Services
{
    public static class SystemSettingsService
    {
        // The persisted singleton is authoritative. A missing row uses safe defaults
        // without writing to the database from a read path.
        public static SystemSetting Read(IRepository<SystemSetting> repository)
        {
            return repository.List().OrderBy(setting => setting.Id).FirstOrDefault() ?? new SystemSetting();
        }
    }
}
