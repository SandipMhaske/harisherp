using HarishERP.AuthServer.Services;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

namespace HarishERP.AuthServer.Extensions;

public static class EmailSenderExtensions
{
    public static Task SendEmailConfirmationAsync(this IEmailSender emailSender, string email, string link)
    {
        return emailSender.SendEmailAsync(email, "Confirm your email - HarishERP",
            $"Please confirm your account by clicking this link: <a href='{HtmlEncoder.Default.Encode(link)}'>Click Here</a>");
    }
}