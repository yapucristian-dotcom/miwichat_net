using System.Data;
using Dapper;

namespace MiwiChat.Infrastructure.Postgres;

internal static class VerdadEsquema
{
    private static readonly SemaphoreSlim Candado = new(1, 1);
    private static bool _listo;

    public static async Task AsegurarAsync(IDbConnection cn)
    {
        if (_listo) return;
        await Candado.WaitAsync();
        try
        {
            if (_listo) return;
            await cn.ExecuteAsync(Tablas);
            await SembrarAsync(cn);
            _listo = true;
        }
        finally
        {
            Candado.Release();
        }
    }

    private static async Task SembrarAsync(IDbConnection cn)
    {
        foreach (var (codigo, nombre, adulta) in Categorias)
        {
            await cn.ExecuteAsync(
                """
                INSERT INTO categorias_verdad (codigo, nombre, es_adulta)
                VALUES (@codigo, @nombre, @adulta)
                ON CONFLICT (codigo) DO NOTHING
                """,
                new { codigo, nombre, adulta });
        }

        foreach (var (codigo, texto) in Preguntas)
        {
            await cn.ExecuteAsync(
                """
                INSERT INTO preguntas_verdad (categoria_id, texto, intensidad)
                SELECT c.id, @texto, 1
                FROM categorias_verdad c
                WHERE c.codigo = @codigo
                  AND NOT EXISTS (
                    SELECT 1 FROM preguntas_verdad p WHERE p.categoria_id = c.id AND p.texto = @texto
                  )
                """,
                new { codigo, texto });
        }

        foreach (var (codigo, texto, tipo, segundos) in Retos)
        {
            await cn.ExecuteAsync(
                """
                INSERT INTO retos_verdad (categoria_id, descripcion, tipo_respuesta, duracion_max_segundos, intensidad)
                SELECT c.id, @texto, @tipo, @segundos, 1
                FROM categorias_verdad c
                WHERE c.codigo = @codigo
                  AND NOT EXISTS (
                    SELECT 1 FROM retos_verdad r WHERE r.categoria_id = c.id AND r.descripcion = @texto
                  )
                """,
                new { codigo, texto, tipo, segundos });
        }
    }

    private static readonly (string Codigo, string Nombre, bool Adulta)[] Categorias =
    [
        ("personales", "Personales", false),
        ("intimas", "Íntimas", false),
        ("trabajo", "Trabajo", false),
        ("eroticas", "Eróticas", true),
        ("divertidas", "Divertidas", false)
    ];

    private static readonly (string Codigo, string Texto)[] Preguntas =
    [
        ("personales", "¿Qué costumbre tuya casi nadie conoce?"),
        ("personales", "¿Qué harías con un día libre y sin el teléfono?"),
        ("personales", "¿Cuál es el cumplido que más recuerdas?"),
        ("personales", "¿Qué miedo pequeño todavía te acompaña?"),
        ("personales", "¿Qué canción te representa esta semana?"),
        ("personales", "¿Qué lugar te gustaría conocer sin prisa?"),
        ("personales", "¿Qué hábito te gustaría soltar y cuál te gustaría cuidar?"),
        ("personales", "¿A quién llamarías si tuvieras una buena noticia?"),
        ("personales", "¿Qué te hace sentir orgulloso de ti, aunque sea algo pequeño?"),
        ("personales", "¿Qué película o serie volverías a ver ahora mismo?"),
        ("personales", "¿Qué comida te arregla un mal día?"),
        ("personales", "¿Qué promesa te hiciste y todavía quieres cumplir?"),
        ("intimas", "¿Qué te cuesta pedir cuando lo necesitas?"),
        ("intimas", "¿Qué recuerdo te ablanda aunque no lo cuentes seguido?"),
        ("intimas", "¿Qué parte de ti te gustaría que entendieran mejor?"),
        ("intimas", "¿Cuándo fue la última vez que te sentiste muy cuidado?"),
        ("intimas", "¿Qué te ayuda a bajar la guardia con alguien de confianza?"),
        ("intimas", "¿Qué frase te hubiera gustado oír en un momento difícil?"),
        ("intimas", "¿Qué guardas para ti y casi no compartes?"),
        ("intimas", "¿Cómo te gusta que te consuelen?"),
        ("intimas", "¿Qué te hace sentir en casa cuando estás con otra persona?"),
        ("intimas", "¿Qué límite tuyo te gustaría que respetaran sin tener que explicarlo dos veces?"),
        ("intimas", "¿Qué agradeces de ti y no sueles decir en voz alta?"),
        ("intimas", "¿Qué te da paz al final del día?"),
        ("trabajo", "¿Qué parte de tu día de trabajo te gusta de verdad?"),
        ("trabajo", "¿Qué habilidad laboral te gustaría aprender este año?"),
        ("trabajo", "¿Qué haces para desconectarte al terminar de trabajar?"),
        ("trabajo", "¿Qué consejo le darías a alguien que empieza en tu rubro?"),
        ("trabajo", "¿Qué tarea postergas y por qué?"),
        ("trabajo", "¿Quién te enseñó algo útil en el trabajo?"),
        ("trabajo", "¿Qué parte de tu trabajo te gustaría que fuera más simple?"),
        ("trabajo", "¿Prefieres trabajar en silencio o con gente cerca?"),
        ("trabajo", "¿Qué logro laboral, chico o grande, todavía te alegra?"),
        ("trabajo", "¿Qué harías si tuvieras una tarde libre entre semana?"),
        ("trabajo", "¿Qué herramienta o truco te salva el día?"),
        ("trabajo", "¿Cómo te gusta que te den una corrección?"),
        ("divertidas", "¿Cuál es la comida que defenderías contra cualquiera?"),
        ("divertidas", "¿Qué canción te hace moverte aunque no quieras?"),
        ("divertidas", "¿Qué objeto inútil no puedes tirar?"),
        ("divertidas", "¿Cuál es tu historia más torpe y graciosa?"),
        ("divertidas", "¿Qué apodo ridículo aceptarías por un día?"),
        ("divertidas", "¿Qué animal serías en una oficina?"),
        ("divertidas", "¿Qué talento inútil dominas?"),
        ("divertidas", "¿Qué mentira piadosa se te da demasiado bien?"),
        ("divertidas", "¿Qué concurso de televisión ganarías sin estudiar?"),
        ("divertidas", "¿Qué harías si fueras invisible solo cinco minutos?"),
        ("divertidas", "¿Qué emoji te representa hoy?"),
        ("divertidas", "¿Qué frase tuya la gente repite para burlarse con cariño?"),
        ("eroticas", "¿Qué detalle cotidiano te parece atractivo en alguien?"),
        ("eroticas", "¿Prefieres una charla larga o un silencio cómodo con alguien que te gusta?"),
        ("eroticas", "¿Qué cumplido, dicho con respeto, te gusta recibir?"),
        ("eroticas", "¿Qué hace que una cita se sienta a gusto y sin presión?"),
        ("eroticas", "¿Qué conversación te hace querer conocer mejor a alguien que te atrae?"),
        ("eroticas", "¿Prefieres un mensaje corto y claro o una charla larga cuando hay interés?"),
        ("eroticas", "¿Qué gesto de cortesía te hace sentir cómodo con alguien que te gusta?"),
        ("eroticas", "¿Cómo te gusta que te propongan verse de nuevo, sin presión?"),
        ("eroticas", "¿Te atrae más la voz, la risa o la forma de conversar?"),
        ("eroticas", "¿Prefieres el coqueteo lento o que alguien sea directo y amable?"),
        ("eroticas", "¿Qué canción te pone de humor romántico?"),
        ("eroticas", "¿Cómo sería tu noche ideal con alguien que te gusta, sin apuros?"),
        ("eroticas", "¿Qué te hace sentir mariposas: un mensaje, una mirada o una risa?"),
        ("eroticas", "¿Te gusta más que te tomen de la mano o que te escriban algo bonito?"),
        ("eroticas", "¿Qué olor o perfume te resulta atractivo?"),
        ("eroticas", "¿Prefieres que te sorprendan o que te pregunten antes?"),
        ("eroticas", "¿Qué detalle pequeño te hace pensar en alguien todo el día?"),
        ("eroticas", "¿Cómo notas que hay química y no solo simpatía?"),
        ("eroticas", "¿Qué límite quieres que respeten desde la primera cita?"),
        ("eroticas", "¿Te atrae más alguien tímido o alguien que coquetea con calma?"),
        ("eroticas", "¿Qué te gustaría oír, con respeto, cuando hay tensión bonita?"),
        ("eroticas", "¿Prefieres un beso breve y luego reír, o seguir conversando un rato?"),
        ("eroticas", "¿Qué fantasía inocente te gustaría en una cita: bailar, caminar de noche o quedarte charlando?"),
        ("eroticas", "¿Cómo te gusta que te pidan un beso, y qué haces si todavía no quieres?"),
        ("eroticas", "¿Qué apodo o palabra cariñosa te gusta, dicha con cuidado?"),
        ("eroticas", "¿Prefieres cartas, audios o miradas cuando alguien te interesa?"),
        ("eroticas", "¿Qué te hace sentir deseado y a la vez seguro?"),
        ("eroticas", "¿Quién suele escribir primero cuando hay interés, tú o la otra persona?"),
        ("eroticas", "¿Cuánto tardas en responder cuando alguien te gusta de verdad?"),
        ("eroticas", "¿Prefieres una cita de café, de cena o de caminata?"),
        ("eroticas", "¿Te gusta más una cita de día o una cita de noche?"),
        ("eroticas", "¿Qué pregunta haces en una segunda cita para conocer mejor a alguien?"),
        ("eroticas", "¿Cómo invitas a quedarse un rato más sin que suene a presión?"),
        ("eroticas", "¿Prefieres despedirte con un abrazo o pedir un beso?"),
        ("eroticas", "¿Qué te hace sonrojarte de una forma agradable?"),
        ("eroticas", "¿Compartes auriculares, postre o playlist en una cita?"),
        ("eroticas", "¿Te gusta cocinar juntos o que alguien cocine para ti?"),
        ("eroticas", "¿Prefieres planear la cita o que sea improvisada?"),
        ("eroticas", "¿Qué canción dedicarías si la química ya se nota?"),
        ("eroticas", "¿Cómo coqueteas cuando estás tímido?"),
        ("eroticas", "¿Qué mensaje relees cuando alguien te interesa?"),
        ("eroticas", "¿Prefieres una llamada tarde o un texto de buenas noches?"),
        ("eroticas", "¿Qué hora del día te gusta más para conversar con alguien que te atrae?"),
        ("eroticas", "¿Te gustan los apodos desde el inicio o más adelante?"),
        ("eroticas", "¿Qué detalle recuerdas de alguien para demostrarle que escuchaste?"),
        ("eroticas", "¿Cómo pides disculpas si un coqueteo salió torpe?"),
        ("eroticas", "¿Qué significa para ti ir despacio con alguien que te gusta?"),
        ("eroticas", "¿Qué luz verde notas pronto cuando hay una buena conexión?"),
        ("eroticas", "¿Qué señal te hace querer una segunda cita?"),
        ("eroticas", "¿Prefieres que te digan las cosas de frente o con un poco de misterio?"),
        ("eroticas", "¿Te gusta el contacto visual largo o te pone nervioso?"),
        ("eroticas", "¿Qué cumplido te parece demasiado y cuál te encanta?"),
        ("eroticas", "¿Cómo preguntas si la otra persona se siente cómoda?"),
        ("eroticas", "¿Prefieres flores, una nota o nada material en una cita?"),
        ("eroticas", "¿Te atrae más alguien que escucha o alguien que cuenta historias?"),
        ("eroticas", "¿Qué ciudad o barrio elegirías para una caminata romántica?"),
        ("eroticas", "¿Te gusta compartir abrigo si llueve o prefieres reírte y correr?"),
        ("eroticas", "¿Qué pedirías de comer si quieres que la cita se sienta especial?"),
        ("eroticas", "¿Prefieres sentarte frente a frente o al lado?"),
        ("eroticas", "¿Qué haces con las manos cuando estás nervioso y te gusta alguien?"),
        ("eroticas", "¿Te gusta que te escriban de mañana o solo de noche?"),
        ("eroticas", "¿Qué frase borras antes de enviar un mensaje coqueto?"),
        ("eroticas", "¿Cuándo te animas a decir que alguien te gusta?"),
        ("eroticas", "¿Prefieres un silencio cómodo o llenar cada pausa?"),
        ("eroticas", "¿Qué tema evita que una cita se vuelva un interrogatorio?"),
        ("eroticas", "¿Te gusta bailar en una fiesta o solo en un lugar tranquilo?"),
        ("eroticas", "¿Qué película usarías como excusa para una cita en casa?"),
        ("eroticas", "¿Prefieres que elijan el lugar o elegirlo tú?"),
        ("eroticas", "¿Cómo celebrarías un mes de conversaciones con alguien que te atrae?"),
        ("eroticas", "¿Qué libro, canción o serie prestarías para seguir hablando?"),
        ("eroticas", "¿Te gusta más el humor o la ternura cuando coqueteas?"),
        ("eroticas", "¿Qué gesto pequeño te hace sentir elegido?"),
        ("eroticas", "¿Prefieres una foto juntos, solo si ambos quieren, o ninguna foto?"),
        ("eroticas", "¿Qué límite pones con las fotos desde el principio?"),
        ("eroticas", "¿Te gusta que te tomen de la cintura al caminar o solo de la mano?"),
        ("eroticas", "¿Cómo te gusta que cierre una cita: un audio, un beso o un hasta mañana?"),
        ("eroticas", "¿Qué te da más nervios: el primer mensaje o la primera cita?"),
        ("eroticas", "¿Prefieres que te hablen bonito en público o en privado?"),
        ("eroticas", "¿Qué palabra te suena íntima sin ser explícita?"),
        ("eroticas", "¿Te gusta que recuerden cómo tomas el café?"),
        ("eroticas", "¿Qué harías si los dos se quedan sin tema y la cita sigue estando bien?"),
        ("eroticas", "¿Prefieres una terraza, una cocina o un parque para conversar?"),
        ("eroticas", "¿Qué canción lenta elegirías para un único baile?"),
        ("eroticas", "¿Te atrae alguien que pregunta o alguien que adivina con cuidado?"),
        ("eroticas", "¿Cómo dices que quieres verte otra vez sin sonar urgente?"),
        ("eroticas", "¿Qué cumplido darías sobre la forma de reír de alguien?"),
        ("eroticas", "¿Prefieres cartas de papel o notas en el teléfono?"),
        ("eroticas", "¿Qué te hace confiar pronto en alguien que te atrae?"),
        ("eroticas", "¿Te gusta el coqueteo con amigos cerca o solo a solas?"),
        ("eroticas", "¿Qué promesa pequeña te gustaría en una cita?"),
        ("eroticas", "¿Prefieres que te miren mientras hablas o que te escuchen mirando el café?"),
        ("eroticas", "¿Qué historia ligera cuentas para romper el hielo?"),
        ("eroticas", "¿Te gusta que te acompañen a casa o despedirte en la puerta del lugar?"),
        ("eroticas", "¿Cómo pides espacio si una cita va más rápido de lo que quieres?"),
        ("eroticas", "¿Qué detalle de cortesía te parece romántico de verdad?"),
        ("eroticas", "¿Prefieres un brindis, un postre compartido o las dos cosas?"),
        ("eroticas", "¿Qué te gustaría que recordaran de ti después de la primera cita?"),
        ("eroticas", "¿Te gusta más la anticipación de un mensaje o ver a la persona?"),
        ("eroticas", "¿Qué pregunta no te gusta que te hagan tan pronto?"),
        ("eroticas", "¿Qué agradeces cuando alguien respeta un no con una sonrisa?")
    ];

    private static readonly (string Codigo, string Texto, string Tipo, int? Segundos)[] Retos =
    [
        ("personales", "Cuenta en una frase qué te hace sentir en casa.", "texto", null),
        ("personales", "Graba 10 segundos contando el mejor momento de tu semana.", "audio", 20),
        ("personales", "Escribe el plan perfecto para tu próximo día libre.", "texto", null),
        ("personales", "Graba el nombre del lugar al que te escaparías este fin de semana y por qué.", "audio", 15),
        ("personales", "Escribe tres palabras que te describan hoy.", "texto", null),
        ("personales", "Graba un consejo que te diste a ti mismo y todavía te sirve.", "audio", 15),
        ("intimas", "Escribe, sin dar datos de otras personas, algo que agradeces de ti.", "texto", null),
        ("intimas", "Di en voz alta una frase amable que te dirías en un mal día.", "audio", 20),
        ("intimas", "Escribe qué necesitas cuando estás triste, sin contar la historia de otra persona.", "texto", null),
        ("intimas", "Graba una frase que te gustaría recibir de alguien de confianza.", "audio", 15),
        ("intimas", "Escribe un límite que quieres cuidar en tus relaciones.", "texto", null),
        ("intimas", "Graba qué te hace sentir acompañado, en diez segundos.", "audio", 15),
        ("trabajo", "Explica tu trabajo como si se lo contaras a un niño.", "texto", null),
        ("trabajo", "Graba el sonido de tu lugar de trabajo, sin mostrar a nadie.", "audio", 15),
        ("trabajo", "Escribe el título de tu trabajo como si fuera una película.", "texto", null),
        ("trabajo", "Graba un consejo breve para tu yo del primer día de trabajo.", "audio", 15),
        ("trabajo", "Escribe qué parte de tu día laboral te recarga y cuál te agota.", "texto", null),
        ("trabajo", "Graba cómo celebras un logro pequeño, aunque sea con un café.", "audio", 15),
        ("divertidas", "Haz una foto de tu mano formando un corazón o una estrella.", "foto", null),
        ("divertidas", "Graba 8 segundos saludando con un acento inventado.", "video", 15),
        ("divertidas", "Canta, desafinado vale, el estribillo de una canción que te guste.", "audio", 20),
        ("divertidas", "Escribe el título de la película de tu vida.", "texto", null),
        ("divertidas", "Haz una foto de un objeto cotidiano y ponle un nombre de superhéroe.", "foto", null),
        ("divertidas", "Graba cinco segundos de tu mejor imitación de un animal.", "video", 15),
        ("divertidas", "Escribe un chiste corto, aunque sea malo.", "texto", null),
        ("divertidas", "Graba una risa falsa y luego tu risa de verdad.", "audio", 15),
        ("eroticas", "Describe con respeto qué te hace sentir química con alguien, sin nombrar cuerpos ni actos.", "texto", null),
        ("eroticas", "Graba una frase coqueta y respetuosa, sin pedir nada íntimo a nadie.", "audio", 15),
        ("eroticas", "Escribe un cumplido elegante, sin describir el cuerpo de nadie.", "texto", null),
        ("eroticas", "Graba una invitación breve a conversar, con respeto y sin insistir.", "audio", 15),
        ("eroticas", "Escribe cómo pedirías una segunda cita y deja claro que la otra persona puede decir que no.", "texto", null),
        ("eroticas", "Graba diez segundos con una frase que invite a seguir hablando, sin pedir nada íntimo.", "audio", 15),
        ("eroticas", "Escribe tu cita ideal en tres frases, sin describir cuerpos.", "texto", null),
        ("eroticas", "Graba cómo dirías “me gustas” con calma y sin presionar.", "audio", 15),
        ("eroticas", "Escribe un mensaje de buenas noches, corto y coqueto.", "texto", null),
        ("eroticas", "Graba una invitación a bailar una canción lenta y acepta de antemano un no.", "audio", 15),
        ("eroticas", "Escribe un cumplido sobre la voz, la risa o la forma de pensar de alguien.", "texto", null),
        ("eroticas", "Graba cómo preguntarías si puedes dar un beso, y di que un no también está bien.", "audio", 15),
        ("eroticas", "Escribe tres cosas que te atraen y que no sean una descripción del cuerpo.", "texto", null),
        ("eroticas", "Graba una frase que tranquilice a alguien nervioso en una primera cita.", "audio", 15),
        ("eroticas", "Escribe el título de la canción que pondrías si hubiera química.", "texto", null),
        ("eroticas", "Graba un brindis corto por una noche agradable y sin apuros.", "audio", 15),
        ("eroticas", "Escribe cómo pedirías permiso para tomar de la mano.", "texto", null),
        ("eroticas", "Graba una frase cariñosa que te gustaría recibir al oído, sin nada explícito.", "audio", 15),
        ("eroticas", "Haz una foto de una nota escrita a mano con un cumplido, sin mostrar tu cara ni tu cuerpo.", "foto", null),
        ("eroticas", "Haz una foto de la bebida o el postre que pedirías en una cita.", "foto", null),
        ("eroticas", "Haz una foto de tus manos formando un corazón.", "foto", null),
        ("eroticas", "Haz una foto de la canción que pondrías si hubiera química. Solo se ve la pantalla.", "foto", null),
        ("eroticas", "Haz una foto del lugar, real o en una imagen, donde te gustaría tener una cita tranquila.", "foto", null),
        ("eroticas", "Haz una foto de un detalle romántico que tengas cerca: una flor, una vela o una taza. Sin personas.", "foto", null),
        ("eroticas", "Haz una foto de la ropa que te pondrías para una cita, doblada o colgada. Sin ponértela ni mostrar el cuerpo.", "foto", null),
        ("eroticas", "Haz una foto de un mensaje coqueto escrito en un papel. Sin datos personales ni fotos de nadie.", "foto", null),
        ("eroticas", "Escribe un mensaje de buenos días, breve y coqueto.", "texto", null),
        ("eroticas", "Graba cómo dirías que pensaste en alguien, sin exigir una respuesta.", "audio", 15),
        ("eroticas", "Escribe el plan de una cita de una hora, sin apuros.", "texto", null),
        ("eroticas", "Haz una foto de dos tazas juntas, como una invitación a un café. Sin personas.", "foto", null),
        ("eroticas", "Graba una pregunta amable para una segunda cita.", "audio", 15),
        ("eroticas", "Escribe un cumplido sobre la risa, la amabilidad o la forma de escuchar.", "texto", null),
        ("eroticas", "Haz una foto de una flor, un dibujo de una flor o un ramo. Sin personas.", "foto", null),
        ("eroticas", "Tararea diez segundos de la canción que te pone romántico.", "audio", 15),
        ("eroticas", "Escribe cómo preguntarías si puedes avisar cuando llegues a casa.", "texto", null),
        ("eroticas", "Haz una foto de una mesa puesta para dos. Sin mostrar a nadie.", "foto", null),
        ("eroticas", "Graba una despedida dulce: que llegue bien y que avise.", "audio", 15),
        ("eroticas", "Escribe tres lugares de tu ciudad para una caminata tranquila.", "texto", null),
        ("eroticas", "Haz una foto de una luz cálida, una vela o una lámpara. Sin personas.", "foto", null),
        ("eroticas", "Graba cómo ofrecerías tu abrigo si hace frío.", "audio", 15),
        ("eroticas", "Escribe una nota de dos líneas que diga que te gustó ver a alguien.", "texto", null),
        ("eroticas", "Haz una foto de un postre partido en dos. Sin personas.", "foto", null),
        ("eroticas", "Graba una frase para un silencio agradable en medio de la cita.", "audio", 15),
        ("eroticas", "Escribe cómo pedirías cambiar de tema si algo te incomoda.", "texto", null),
        ("eroticas", "Haz una foto del libro o de la película que propondrías ver juntos. Solo el objeto.", "foto", null),
        ("eroticas", "Graba cómo dirías que prefieres ir más despacio.", "audio", 15),
        ("eroticas", "Escribe un brindis de una sola frase.", "texto", null),
        ("eroticas", "Haz una foto de los zapatos que te pondrías para salir. Sin mostrar el cuerpo.", "foto", null),
        ("eroticas", "Graba una invitación a compartir un postre.", "audio", 15),
        ("eroticas", "Escribe el título de la playlist de una cita.", "texto", null),
        ("eroticas", "Haz una foto de una nota en el teléfono que diga ¿nos vemos? Sin otros datos en pantalla.", "foto", null),
        ("eroticas", "Graba cómo preguntarías si puedes escribir más tarde.", "audio", 15),
        ("eroticas", "Escribe un cumplido que no hable del cuerpo.", "texto", null),
        ("eroticas", "Haz una foto de una servilleta con un corazón dibujado.", "foto", null),
        ("eroticas", "Graba un gracias por la cita, como si ya hubiera terminado.", "audio", 15),
        ("eroticas", "Escribe qué pedirías de beber para los dos.", "texto", null),
        ("eroticas", "Haz una foto de una ventana, un cielo o un atardecer que te gustaría compartir.", "foto", null),
        ("eroticas", "Graba una risa suave y la frase me caes bien.", "audio", 15),
        ("eroticas", "Escribe cómo confirmarías la hora de una cita.", "texto", null),
        ("eroticas", "Haz una foto de un mapa o una pantalla con un parque marcado. Sin datos personales.", "foto", null),
        ("eroticas", "Graba cómo dirías que estás nervioso y que te gusta estarlo.", "audio", 15),
        ("eroticas", "Escribe una pregunta para conocer el gusto musical de alguien.", "texto", null),
        ("eroticas", "Haz una foto de un ingrediente con el que cocinarías para alguien.", "foto", null),
        ("eroticas", "Graba una invitación a conversar diez minutos más y acepta de antemano un no.", "audio", 15),
        ("eroticas", "Escribe un apodo cariñoso suave y por qué lo elegirías.", "texto", null),
        ("eroticas", "Haz una foto de dos sillas vacías, juntas.", "foto", null),
        ("eroticas", "Graba cómo pedirías permiso para un abrazo.", "audio", 15),
        ("eroticas", "Escribe el primer mensaje que enviarías después de una cita.", "texto", null),
        ("eroticas", "Haz una foto de una flor de papel o de un dibujo hecho por ti.", "foto", null),
        ("eroticas", "Graba una frase de buenos días que no pida foto ni ubicación.", "audio", 15),
        ("eroticas", "Escribe tres acuerdos para una cita: respeto, calma y poder decir que no.", "texto", null),
        ("eroticas", "Graba la frase cuando quieras, no hay prisa.", "audio", 15),
        ("eroticas", "Escribe una dedicatoria corta para una canción.", "texto", null),
        ("eroticas", "Haz una foto de una entrada o de una pantalla de una función que verías en pareja. Sin datos bancarios.", "foto", null),
        ("eroticas", "Graba un cierre: me gustó hablar contigo.", "audio", 15),
        ("eroticas", "Escribe una pregunta gentil para saber si la otra persona quiere verse de nuevo.", "texto", null)
    ];

    private const string Tablas = """
        CREATE TABLE IF NOT EXISTS public.categorias_verdad (
            id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            codigo text NOT NULL UNIQUE,
            nombre text NOT NULL,
            es_adulta boolean NOT NULL DEFAULT false,
            activa boolean NOT NULL DEFAULT true
        );
        CREATE TABLE IF NOT EXISTS public.preguntas_verdad (
            id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            categoria_id bigint NOT NULL REFERENCES public.categorias_verdad(id),
            texto text NOT NULL,
            intensidad smallint NOT NULL DEFAULT 1,
            activa boolean NOT NULL DEFAULT true
        );
        CREATE TABLE IF NOT EXISTS public.retos_verdad (
            id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            categoria_id bigint NOT NULL REFERENCES public.categorias_verdad(id),
            descripcion text NOT NULL,
            tipo_respuesta text NOT NULL,
            duracion_max_segundos integer,
            intensidad smallint NOT NULL DEFAULT 1,
            activa boolean NOT NULL DEFAULT true,
            CONSTRAINT chk_retos_verdad_tipo CHECK (tipo_respuesta IN ('texto', 'audio', 'foto', 'video'))
        );
        CREATE TABLE IF NOT EXISTS public.salas_verdad (
            id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            anfitrion_id bigint NOT NULL REFERENCES public.usuarios(id),
            nombre character varying(80) NOT NULL,
            estado character varying(20) NOT NULL DEFAULT 'esperando',
            rondas smallint NOT NULL DEFAULT 1,
            vuelta smallint NOT NULL DEFAULT 0,
            turno_usuario_id bigint,
            fase character varying(20),
            vence_at timestamp with time zone,
            iniciado_at timestamp with time zone,
            terminado_at timestamp with time zone,
            creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
            actualizado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
            CONSTRAINT chk_salas_verdad_estado CHECK (estado IN ('esperando', 'en_juego', 'terminada')),
            CONSTRAINT chk_salas_verdad_rondas CHECK (rondas BETWEEN 1 AND 3)
        );
        CREATE TABLE IF NOT EXISTS public.participantes_verdad (
            id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            sala_id bigint NOT NULL REFERENCES public.salas_verdad(id) ON DELETE CASCADE,
            usuario_id bigint NOT NULL REFERENCES public.usuarios(id),
            pases_usados smallint NOT NULL DEFAULT 0,
            consentimiento_adulto boolean NOT NULL DEFAULT false,
            creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
            UNIQUE (sala_id, usuario_id)
        );
        CREATE TABLE IF NOT EXISTS public.sala_verdad_categorias (
            sala_id bigint NOT NULL REFERENCES public.salas_verdad(id) ON DELETE CASCADE,
            categoria_id bigint NOT NULL REFERENCES public.categorias_verdad(id),
            PRIMARY KEY (sala_id, categoria_id)
        );
        CREATE TABLE IF NOT EXISTS public.turnos_verdad (
            id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            sala_id bigint NOT NULL REFERENCES public.salas_verdad(id) ON DELETE CASCADE,
            usuario_id bigint NOT NULL REFERENCES public.usuarios(id),
            numero integer NOT NULL,
            modalidad text NOT NULL,
            pregunta_id bigint,
            reto_id bigint,
            estado text NOT NULL,
            texto text,
            url text,
            mime text,
            creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
            respondido_at timestamp with time zone
        );
        CREATE INDEX IF NOT EXISTS idx_turnos_verdad_sala ON public.turnos_verdad (sala_id, id);
        """;
}
