# Gym Running Tracker

App personal de fitness para Android: entrenamiento de fuerza, nutrición, medidas corporales y pasos.
Funciona sin conexión y guarda todo cifrado en el teléfono.

Plan completo (investigación, MVP, historias, arquitectura, roadmap):
[App Fitness Personal — Investigación y Planificación](https://claude.ai/artifact/MT3fkSfH5XJrHrZPiFNNQz)

## Stack

- .NET 11 + .NET MAUI, solo Android 9+ (API 28)
- XAML + MVVM con CommunityToolkit.Mvvm
- SQLite cifrado (sqlite-net + SQLite3 Multiple Ciphers); clave en SecureStorage
- xUnit

## Estructura

```
src/
  GymTracker.Core/    # entidades, interfaces, cálculos (sin MAUI; reutilizable en una web futura)
  GymTracker.Data/    # SQLite cifrado, migraciones, repositorios, exportar/importar
  GymTracker.App/     # app MAUI (Features/<módulo>/Views|ViewModels)
tests/
  GymTracker.Core.Tests/
  GymTracker.Data.Tests/   # usan una BD cifrada real en un archivo temporal
docs/
  adr/                # decisiones de arquitectura
  dependencies.md
```

## Comandos

```
dotnet test GymRunningTracker.slnx
dotnet build src/GymTracker.App -t:Run      # con un teléfono o emulador conectado
```

## Roadmap — Etapa 1 (MVP)

Cada módulo se prueba en el teléfono y se aprueba antes del siguiente.

- [x] 1. Base: BD cifrada, migraciones, papelera de 30 días, exportar/importar JSON y CSV, perfil
- [ ] 2. Cuerpo: peso y medidas
- [ ] 3. Ejercicios y rutinas
- [ ] 4. Sesión activa y descanso
- [ ] 5. Nutrición y agua
- [ ] 6. Pasos (Health Connect)
- [ ] 7. Dashboard y gráficos

## Módulo 1 — prueba manual en el teléfono

1. Abrir la app: arranca en tema oscuro con 4 pestañas (Inicio, Entrenar, Nutrición, Progreso).
2. Inicio → *Completar perfil*: escribir nombre y altura, cambiar a Imperial (la altura se convierte), guardar.
3. Volver a Inicio: saluda por el nombre. Cerrar la app a la fuerza y abrirla: el perfil sigue ahí.
4. Ajustes → *Exportar copia (JSON)*: elegir carpeta; el archivo se guarda.
5. Ajustes → *Exportar para hojas de cálculo (CSV)*: se guarda un .zip con un CSV por tabla.
6. Desinstalar, reinstalar y *Importar copia (JSON)*: vuelve el perfil.
