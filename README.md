# Tabletop Muster

A browser-based army list builder for tabletop miniature wargames, inspired by Warhammer 40,000. Build armies from the available units, get automatic point calculation and points limit checks, and add your own custom units.

Project developed for the course **Zespołowe Tworzenie Projektów IT** (Team IT Project Development) at Opole University of Technology, winter semester 2026/2027.

**Team:** Marcin Dziony, Przemysław Kowal

## Documentation

- [Project specification](docs/project-specification.md): vision, value proposition, requirements, user stories, MVP, backlog
- [Schedule](docs/schedule.md): Gantt chart and project stages

## Tech Stack

C# (.NET 10), ASP.NET Core Razor Pages, Entity Framework Core, SQLite, ASP.NET Core Identity, Bootstrap

## Running the app

```bash
dotnet run --urls http://0.0.0.0:5000
```

Run it from `src/TabletopMuster`. The app will be available at `http://localhost:5000`.

On first start the app creates the SQLite database (`src/TabletopMuster/database/tabletop.db`), applies all
EF Core migrations and seeds the built-in catalogue (2 game systems, 5 factions, 21 units). Delete the
`database` folder to start over with a clean database.

## Features

- Registration, login and logout (ASP.NET Core Identity)
- Unit catalogue per game system and faction, with search and filters
- Army lists: create, edit, delete; automatic point calculation (checked again on the server) and a warning when the points limit is exceeded
- Custom (homebrew) units with stats, rules and an optional picture, usable in army lists of their faction; visible only to their author
- Number of models per squad
- Copying, printing and exporting army lists (JSON); importing an exported list
- Each user sees and changes only their own army lists and custom units

## Running the tests

```bash
dotnet test
```

The tests (`tests/TabletopMuster.Tests`) check the army list logic against an in-memory SQLite database.
