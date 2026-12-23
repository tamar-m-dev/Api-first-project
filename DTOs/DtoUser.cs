using System.ComponentModel.DataAnnotations;

namespace DTOs
{
    public record DtoUser(string Name, [EmailAddress][Required] string Email);
    public record DtoUserPresentation(int Id, string Name, string Email);
    public record DtoUserForCreate(string Name, [EmailAddress][Required] string Email, [Required] string Password);
    //This DTO carries a Password: the assignment asks that such a DTO is only a request DTO and is never returned to the client. Is it used only for the update request?
    public record DtoUserForUpdate(string Name, [EmailAddress][Required] string Email, [Required] string Password);
    public record DtoLoginUser([EmailAddress, Required] string Email, [Required] string Password);
}
