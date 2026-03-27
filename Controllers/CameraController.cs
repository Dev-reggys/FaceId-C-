using Microsoft.AspNetCore.Mvc;
using OpenCvSharp;
using OpenCvSharp.Face;
using FaceId.Models;
using System.Text.Json;

namespace FaceId.Controllers
{
    public class CameraController : Controller
    {
        private readonly IWebHostEnvironment _env;
        private static CascadeClassifier faceCascade = null!;
        private LBPHFaceRecognizer recognizer;
        private string modelPath;
        private string personasFilePath;

        private static readonly object _lock = new();

        private static ReconocimientoDto _ultimo = new ReconocimientoDto
        {
            Encontrado = false,
            Nombre = "Desconocido",
            Confianza = 999,
            Rostros = 0,
            Label = -1,
            Persona = null,
            Timestamp = ""
        };

        public CameraController(IWebHostEnvironment env)
        {
            _env = env;

            string cascadePath = Path.Combine(_env.WebRootPath, "haarcascade_frontalface_default.xml");
            faceCascade = new CascadeClassifier(cascadePath);

            modelPath = Path.Combine(_env.WebRootPath, "model.yml");

            string dataFolder = Path.Combine(_env.WebRootPath, "data");
            if (!Directory.Exists(dataFolder))
                Directory.CreateDirectory(dataFolder);

            personasFilePath = Path.Combine(dataFolder, "personas.json");

            recognizer = LBPHFaceRecognizer.Create();

            InicializarPersonasSiNoExiste();
            CargarModeloSeguro();
        }

        private void CargarModeloSeguro()
        {
            try
            {
                recognizer = LBPHFaceRecognizer.Create();

                if (System.IO.File.Exists(modelPath))
                {
                    var info = new FileInfo(modelPath);

                    if (info.Length == 0)
                    {
                        System.IO.File.Delete(modelPath);
                        recognizer = LBPHFaceRecognizer.Create();
                        return;
                    }

                    recognizer.Read(modelPath);
                }
            }
            catch
            {
                try
                {
                    if (System.IO.File.Exists(modelPath))
                        System.IO.File.Delete(modelPath);
                }
                catch
                {
                }

                recognizer = LBPHFaceRecognizer.Create();
            }
        }

        private void InicializarPersonasSiNoExiste()
        {
            if (System.IO.File.Exists(personasFilePath))
                return;

            var personasIniciales = new List<PersonaInfo>
            {
                new PersonaInfo
                {
                    Label = 0,
                    Nombre = "Delvin",
                    Carnet = "192379",
                    Correo = "delvinanro@gmail.com",
                    Direccion = "Loma_Linda"
                },
                new PersonaInfo
                {
                    Label = 1,
                    Nombre = "Reggys",
                    Carnet = "221192",
                    Correo = "reggysjarquin1@gmail.com",
                    Direccion = "Arge sequeira"
                }
            };

            GuardarPersonas(personasIniciales);
        }

        private List<PersonaInfo> ObtenerPersonas()
        {
            if (!System.IO.File.Exists(personasFilePath))
                return new List<PersonaInfo>();

            var json = System.IO.File.ReadAllText(personasFilePath);
            if (string.IsNullOrWhiteSpace(json))
                return new List<PersonaInfo>();

            return JsonSerializer.Deserialize<List<PersonaInfo>>(json) ?? new List<PersonaInfo>();
        }

        private void GuardarPersonas(List<PersonaInfo> personas)
        {
            var json = JsonSerializer.Serialize(personas, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            System.IO.File.WriteAllText(personasFilePath, json);
        }

        private void ReentrenarModelo()
        {
            string facesPath = Path.Combine(_env.WebRootPath, "Caras");

            if (!Directory.Exists(facesPath))
            {
                recognizer = LBPHFaceRecognizer.Create();

                if (System.IO.File.Exists(modelPath))
                    System.IO.File.Delete(modelPath);

                return;
            }

            var images = new List<Mat>();
            var labels = new List<int>();

            var directories = Directory.GetDirectories(facesPath)
                .OrderBy(d => d)
                .ToArray();

            foreach (var dir in directories)
            {
                string folderName = new DirectoryInfo(dir).Name;

                if (!int.TryParse(folderName, out int label))
                    continue;

                foreach (var file in Directory.GetFiles(dir))
                {
                    Mat img = Cv2.ImRead(file, ImreadModes.Grayscale);

                    if (img.Empty())
                        continue;

                    Cv2.Resize(img, img, new Size(200, 200));
                    Cv2.EqualizeHist(img, img);

                    images.Add(img);
                    labels.Add(label);
                }
            }

            recognizer = LBPHFaceRecognizer.Create();

            if (images.Count > 0)
            {
                recognizer.Train(images, labels);
                recognizer.Save(modelPath);
            }
            else
            {
                if (System.IO.File.Exists(modelPath))
                    System.IO.File.Delete(modelPath);
            }
        }

        [HttpGet]
        public IActionResult TrainModel()
        {
            try
            {
                ReentrenarModelo();
                return Content("Modelo entrenado correctamente");
            }
            catch (Exception ex)
            {
                return Content("Error entrenando modelo: " + ex.Message);
            }
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Agregar()
        {
            return View("~/Views/Camera/Agregar.cshtml");
        }

        [HttpGet]
        public IActionResult Lista()
        {
            var personas = ObtenerPersonas().OrderBy(p => p.Label).ToList();
            return View("~/Views/Camera/Lista.cshtml", personas);
        }

        [HttpGet]
        public IActionResult UltimoReconocimiento()
        {
            lock (_lock)
            {
                return Json(_ultimo);
            }
        }

        [HttpPost]
        public IActionResult Registrar([FromBody] RegistrarPersonaDto dto)
        {
            try
            {
                if (dto == null)
                    return Json(new { success = false, error = "Datos vacíos." });

                if (string.IsNullOrWhiteSpace(dto.Nombre) ||
                    string.IsNullOrWhiteSpace(dto.Carnet) ||
                    string.IsNullOrWhiteSpace(dto.Correo) ||
                    string.IsNullOrWhiteSpace(dto.Direccion))
                {
                    return Json(new { success = false, error = "Todos los campos son obligatorios." });
                }

                if (dto.ImagenesBase64 == null || dto.ImagenesBase64.Count < 10)
                {
                    return Json(new
                    {
                        success = false,
                        error = "Debes capturar al menos 10 fotos."
                    });
                }

                var personas = ObtenerPersonas();

                int nuevoLabel = personas.Count > 0
                    ? personas.Max(p => p.Label) + 1
                    : 0;

                string rutaCaras = Path.Combine(_env.WebRootPath, "Caras", nuevoLabel.ToString());
                if (!Directory.Exists(rutaCaras))
                    Directory.CreateDirectory(rutaCaras);

                int contador = 1;

                foreach (var imagenBase64 in dto.ImagenesBase64)
                {
                    if (string.IsNullOrWhiteSpace(imagenBase64))
                        continue;

                    var partesBase64 = imagenBase64.Split(',');
                    if (partesBase64.Length < 2)
                        continue;

                    var bytes = Convert.FromBase64String(partesBase64[1]);
                    string filePath = Path.Combine(rutaCaras, $"{contador}.png");
                    System.IO.File.WriteAllBytes(filePath, bytes);
                    contador++;
                }

                if (contador <= 10)
                {
                    return Json(new
                    {
                        success = false,
                        error = "No se pudieron guardar correctamente las 10 fotos requeridas."
                    });
                }

                var nuevaPersona = new PersonaInfo
                {
                    Label = nuevoLabel,
                    Nombre = dto.Nombre,
                    Carnet = dto.Carnet,
                    Correo = dto.Correo,
                    Direccion = dto.Direccion
                };

                personas.Add(nuevaPersona);
                GuardarPersonas(personas);

                ReentrenarModelo();

                return Json(new
                {
                    success = true,
                    message = "Persona registrada correctamente con 10 fotos.",
                    label = nuevoLabel
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    error = ex.Message
                });
            }
        }

        [HttpPost]
        public IActionResult Eliminar([FromBody] int label)
        {
            try
            {
                var personas = ObtenerPersonas();
                var persona = personas.FirstOrDefault(p => p.Label == label);

                if (persona == null)
                {
                    return Json(new
                    {
                        success = false,
                        error = "No se encontró la persona."
                    });
                }

                personas.Remove(persona);
                GuardarPersonas(personas);

                string rutaCaras = Path.Combine(_env.WebRootPath, "Caras", label.ToString());
                if (Directory.Exists(rutaCaras))
                {
                    Directory.Delete(rutaCaras, true);
                }

                ReentrenarModelo();

                return Json(new
                {
                    success = true,
                    message = "Persona eliminada correctamente."
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    error = ex.Message
                });
            }
        }

        [HttpPost]
        public IActionResult DetectFace([FromForm] string? imageBase64)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(imageBase64))
                {
                    lock (_lock)
                    {
                        _ultimo = new ReconocimientoDto
                        {
                            Encontrado = false,
                            Nombre = "Desconocido",
                            Confianza = 999,
                            Rostros = 0,
                            Label = -1,
                            Persona = null,
                            Timestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")
                        };
                    }

                    return Json(new { success = false, error = "imageBase64 nulo" });
                }

                var partes = imageBase64.Split(',');
                if (partes.Length < 2)
                    return Json(new { success = false, error = "Base64 inválido" });

                var base64Data = partes[1];
                var bytes = Convert.FromBase64String(base64Data);

                Mat mat = Cv2.ImDecode(bytes, ImreadModes.Color);
                if (mat.Empty())
                    return Json(new { success = false, error = "Imagen inválida" });

                var personas = ObtenerPersonas();

                Mat gray = new Mat();
                Cv2.CvtColor(mat, gray, ColorConversionCodes.BGR2GRAY);
                Cv2.EqualizeHist(gray, gray);

                var faces = faceCascade.DetectMultiScale(gray, 1.1, 4);

                string nombreFinal = "Desconocido";
                PersonaInfo? personaFinal = null;
                int labelFinal = -1;
                double confFinal = 999;

                foreach (var face in faces)
                {
                    Mat faceImage = new Mat(gray, face);
                    Cv2.Resize(faceImage, faceImage, new Size(200, 200));
                    Cv2.EqualizeHist(faceImage, faceImage);

                    try
                    {
                        recognizer.Predict(faceImage, out int predictedLabel, out double confidence);

                        string nombre;
                        PersonaInfo? persona = null;

                        if (confidence < 90)
                        {
                            persona = personas.FirstOrDefault(p => p.Label == predictedLabel);
                            nombre = persona?.Nombre ?? "Desconocido";
                        }
                        else
                        {
                            nombre = "Desconocido";
                        }

                        if (confidence < confFinal)
                        {
                            confFinal = confidence;
                            labelFinal = predictedLabel;
                            nombreFinal = nombre;
                            personaFinal = persona;
                        }

                        Cv2.Rectangle(mat, face, Scalar.Red, 2);

                        Cv2.PutText(
                            mat,
                            $"Nombre: {nombre}  L:{predictedLabel}  C:{confidence:0.00}",
                            new Point(face.X, face.Y - 10),
                            HersheyFonts.HersheySimplex,
                            0.6,
                            Scalar.LimeGreen,
                            2
                        );
                    }
                    catch
                    {
                        Cv2.Rectangle(mat, face, Scalar.Red, 2);

                        Cv2.PutText(
                            mat,
                            "Modelo no entrenado",
                            new Point(face.X, face.Y - 10),
                            HersheyFonts.HersheySimplex,
                            0.6,
                            Scalar.Yellow,
                            2
                        );
                    }
                }

                lock (_lock)
                {
                    _ultimo = new ReconocimientoDto
                    {
                        Encontrado = (personaFinal != null),
                        Nombre = nombreFinal,
                        Confianza = (faces.Length > 0 ? confFinal : 999),
                        Rostros = faces.Length,
                        Label = (faces.Length > 0 ? labelFinal : -1),
                        Persona = personaFinal,
                        Timestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")
                    };
                }

                byte[] resultBytes = mat.ImEncode(".png");
                string resultBase64 = "data:image/png;base64," + Convert.ToBase64String(resultBytes);

                return Json(new { success = true, image = resultBase64 });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }
    }
}