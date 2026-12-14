-- Corte de MiwiChat: los tokens de Sanctum dejan de servir.
-- Las cuentas, perfiles y mensajes siguen en las mismas tablas.
TRUNCATE TABLE personal_access_tokens;
