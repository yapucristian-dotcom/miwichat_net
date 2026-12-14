INSERT INTO paises (codigo_iso, codigo_iso3, nombre, nombre_local, prefijo_telefonico, continente, emoji_bandera)
VALUES
    ('CO', 'COL', 'Colombia', 'Colombia', '57', 'America', '🇨🇴'),
    ('MX', 'MEX', 'México', 'México', '52', 'America', '🇲🇽'),
    ('ES', 'ESP', 'España', 'España', '34', 'Europa', '🇪🇸'),
    ('US', 'USA', 'Estados Unidos', 'United States', '1', 'America', '🇺🇸'),
    ('AR', 'ARG', 'Argentina', 'Argentina', '54', 'America', '🇦🇷')
ON CONFLICT (codigo_iso) DO NOTHING;

INSERT INTO ciudades (pais_id, nombre, codigo, latitud, longitud)
SELECT p.id, c.nombre, c.codigo, c.lat, c.lng
FROM (VALUES
    ('CO', 'Bogotá', 'BOG', 4.7110, -74.0721),
    ('CO', 'Medellín', 'MDE', 6.2442, -75.5812),
    ('MX', 'Ciudad de México', 'MEX', 19.4326, -99.1332),
    ('ES', 'Madrid', 'MAD', 40.4168, -3.7038),
    ('US', 'Miami', 'MIA', 25.7617, -80.1918),
    ('AR', 'Buenos Aires', 'BUE', -34.6037, -58.3816)
) AS c(iso, nombre, codigo, lat, lng)
JOIN paises p ON p.codigo_iso = c.iso
WHERE NOT EXISTS (
    SELECT 1 FROM ciudades x WHERE x.pais_id = p.id AND x.nombre = c.nombre
);

INSERT INTO idiomas (codigo, nombre, nombre_nativo)
VALUES
    ('es', 'Español', 'Español'),
    ('en', 'Inglés', 'English'),
    ('pt', 'Portugués', 'Português'),
    ('fr', 'Francés', 'Français')
ON CONFLICT (codigo) DO NOTHING;

INSERT INTO intereses (codigo, nombre, emoji)
VALUES
    ('musica', 'Música', '🎵'),
    ('viajes', 'Viajes', '✈️'),
    ('cine', 'Cine', '🎬'),
    ('deportes', 'Deportes', '⚽'),
    ('comida', 'Comida', '🍜')
ON CONFLICT (codigo) DO NOTHING;

INSERT INTO preguntas_relampago (enunciado, opcion_a, opcion_b, opcion_c, opcion_d, correcta, ambito)
SELECT v.enunciado, v.a, v.b, v.c, v.d, 0, 'general'
FROM (VALUES
    ('¿Cuál es la capital de Colombia?', 'Bogotá', 'Medellín', 'Cali', 'Cartagena'),
    ('¿Cuántos continentes hay?', '7', '5', '6', '8'),
    ('¿Qué planeta es el más cercano al Sol?', 'Mercurio', 'Venus', 'Tierra', 'Marte'),
    ('¿En qué año llegó el ser humano a la Luna?', '1969', '1965', '1972', '1959'),
    ('¿Cuál es el océano más grande?', 'Pacífico', 'Atlántico', 'Índico', 'Ártico'),
    ('¿Qué idioma se habla en Brasil?', 'Portugués', 'Español', 'Francés', 'Inglés'),
    ('¿Cuántos lados tiene un hexágono?', '6', '5', '8', '7'),
    ('¿Cuál es el metal de símbolo Au?', 'Oro', 'Plata', 'Aluminio', 'Cobre'),
    ('¿Qué animal es el más rápido en tierra?', 'Guepardo', 'León', 'Caballo', 'Avestruz'),
    ('¿Cuál es la moneda de Japón?', 'Yen', 'Won', 'Yuan', 'Dólar'),
    ('¿Qué gas respiramos en mayor cantidad?', 'Nitrógeno', 'Oxígeno', 'CO2', 'Helio'),
    ('¿Cuántos minutos tiene una hora?', '60', '100', '30', '90')
) AS v(enunciado, a, b, c, d)
WHERE NOT EXISTS (
    SELECT 1 FROM preguntas_relampago p WHERE p.enunciado = v.enunciado AND p.ambito = 'general'
);

INSERT INTO palabras_dibujo (palabra)
SELECT w FROM (VALUES
    ('gato'), ('casa'), ('sol'), ('árbol'), ('coche'), ('luna'), ('pez'), ('flor'),
    ('avión'), ('libro'), ('taza'), ('reloj'), ('nube'), ('puente'), ('guitarra'),
    ('pizza'), ('barco'), ('montaña'), ('sombrero'), ('bicicleta')
) AS v(w)
WHERE NOT EXISTS (SELECT 1 FROM palabras_dibujo p WHERE p.palabra = v.w);
