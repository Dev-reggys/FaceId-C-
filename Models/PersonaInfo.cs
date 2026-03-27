namespace FaceId.Models
{
    public class PersonaInfo
    {
        public int Label { get; set; }
        public string Nombre { get; set; } = "";
        public string Carnet { get; set; } = "";
        public string Correo { get; set; } = "";
        public string Direccion { get; set; } = "";
    }

    public class ReconocimientoDto
    {
        public bool Encontrado { get; set; }
        public string Nombre { get; set; } = "Desconocido";
        public double Confianza { get; set; }
        public int Rostros { get; set; }
        public int Label { get; set; } = -1;
        public PersonaInfo? Persona { get; set; }
        public string Timestamp { get; set; } = "";
    }
}