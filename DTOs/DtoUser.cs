using System.ComponentModel.DataAnnotations;

namespace DTOs
{
    public record DtoUser(string Name, [EmailAddress][Required] string Email);
    public record DtoUserPresentation(int Id, string Name, string Email);
    public record DtoUserForCreate(string Name, [EmailAddress][Required] string Email, [Required] string Password);
    public record DtoUserForUpdate(string Name, [EmailAddress][Required] string Email, [Required] string Password);
    public record DtoLoginUser([EmailAddress, Required] string Email, [Required] string Password);
}
