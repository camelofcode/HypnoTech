using System.ComponentModel.DataAnnotations;

namespace HypnoTech.Common.Models.Settings
{
    public class EmailConfig
    {
        public bool EnableEmails { get; set; }

        public string SmtpServer { get; set; }

        [Range(1, 65535)]
        public int SmtpPort { get; set; } = 25;

        public bool UseStartTls { get; set; }

        public string MailboxUser { get; set; }

        public string MailboxPassword { get; set; }

        public string Sender { get; set; }

        public string DefaultRecipient { get; set; }
    }
}
