using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace K9.WebApplication.ViewModels
{
    public class ActivationRecoveryViewModel
    {
        [Required]
        [StringLength(20000, ErrorMessageResourceType = typeof(Globalisation.Dictionary), ErrorMessageResourceName = nameof(Globalisation.Dictionary.ActivationRecoveryInputLimit))]
        [DataType(DataType.MultilineText)]
        [Display(ResourceType = typeof(Globalisation.Dictionary), Name = nameof(Globalisation.Dictionary.ActivationRecoveryAddresses))]
        public string EmailAddresses { get; set; }

        public List<ActivationRecoveryResultItem> Results { get; set; }
    }

    public class ActivationRecoveryResultItem
    {
        public string EmailAddress { get; set; }
        public string Result { get; set; }
    }
}
