# ADR 0002 — SQLite cifrado con SQLite3 Multiple Ciphers

**Estado:** aceptada · 3 dic 2026

- Proveedor: `SQLite3MC.PCLRaw.bundle` con `sqlite-net-base`. Se descartó `sqlite-net-sqlcipher`
  porque depende del bundle SQLCipher de SQLitePCLRaw, que su autor ya no mantiene. SQLite3MC está
  activo, es MIT y trae binarios para Android y Windows (las pruebas usan cifrado real).
- Clave: 256 bits aleatorios creados en la primera ejecución y guardados en SecureStorage (Android Keystore).
- `android:allowBackup="false"`: la copia automática de Android restauraría el archivo cifrado sin su
  clave. La copia de seguridad es la exportación JSON.
- Esquema versionado con `PRAGMA user_version`; cada migración corre en su transacción.
- Todas las entidades: `Id` (Guid), `CreatedAt`, `UpdatedAt`, `DeletedAt` (UTC). Borrar es lógico;
  la papelera se vacía a los 30 días al abrir la app. Cada escritura deja una fila en `ChangeLogEntry`.
