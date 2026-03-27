using System.ComponentModel.DataAnnotations;

namespace FaceId.Models
{
    public class RegistrarPersonaDto
    {
        [Required]
        public string Nombre { get; set; } = "";

        [Required]
        public string Carnet { get; set; } = "";

        [Required]
        [EmailAddress]
        public string Correo { get; set; } = "";

        [Required]
        public string Direccion { get; set; } = "";

        [Required]
        public List<string> ImagenesBase64 { get; set; } = new();
    }
}