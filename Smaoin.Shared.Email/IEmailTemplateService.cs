namespace Smaoin.Shared.Email;

public interface IEmailTemplateService
{
    string Render(string templateName, object model);
}
