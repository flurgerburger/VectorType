# VectorType // Cyberpunk Arcade Typing Game

![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-512BD4?logo=blazor&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Leaderboard-4169E1?logo=postgresql&logoColor=white)
![Tailwind CSS](https://img.shields.io/badge/Tailwind-CSS-38B2AC?logo=tailwind-css&logoColor=white)
![Web Audio API](https://img.shields.io/badge/Audio-Web%20Audio%20API-FF69B4)

**Play:** https://vectortype-production.up.railway.app/

> A fast-paced 2D neon-vector arcade typing game built with **Blazor WebAssembly (.NET 9)** and an **ASP.NET Core** backend, featuring a **60 FPS tick-based C# game loop**, dynamic difficulty scaling, boss sentence encounters, a PostgreSQL-backed **Endless Mode Top 5 Leaderboard**, and zero-dependency Web Audio synthesizer sound effects.

---

## Game Concept & Mechanics

In **VectorType**, hostile alphanumeric vectors descend through the cyber defense grid toward your core perimeter. You control the terminal defense turret at the bottom of the screen.

1. **Precision Target Lock**:
   - As you type the initial character of any incoming hostile, your targeting computer immediately locks onto the nearest threat matching that letter.
   - Letters typed illuminate in **neon green** with glowing target reticles.
   - Completing the word immediately triggers a high-velocity plasma turret beam, annihilating the enemy with particle explosions.
2. **Boss Battles**:
   - At the culmination of Normal Mode waves (or milestone waves in Endless Mode), the **Nexus Overlord** mothership descends.
   - Bosses require typing complete system override sentences before the core countdown reaches zero.
3. **Hull Integrity**:
   - If an enemy crosses the defense perimeter ($Y \ge 88\%$), it breaches the grid, dealing fractional heart damage.
4. **Combo, Live Telemetry & Global Endless Leaderboard**:
   - Consecutive successful word destructions increase your **Combo Multiplier** up to `4.0x`.
   - Real-time telemetry tracks **Live WPM**, **Peak WPM**, **Accuracy %**, and **Hull Integrity**.
   - **Endless Mode** tracks a global **Top 5 Leaderboard** (callsign, score, and WPM) persisted in PostgreSQL, seeded with starter scores on first boot and falling back to memory when running locally without a database.

---

## Architecture & Directory Breakdown

```plaintext
VectorType/
├── Components/
│   ├── BossView.razor               # Mothership dreadnought, health meter, and sentence typing banner
│   ├── DifficultySelector.razor     # Mode selection (Normal/Endless), callsign, and Top 5 leaderboard table
│   ├── EnemyIcon.razor              # Vector SVG ship icons for enemy types
│   ├── EnemyView.razor              # Vector SVG ships, target brackets, threat badges, and letter highlighting
│   ├── GameOverModal.razor          # System failure screen with match metrics and Endless leaderboard table
│   ├── Hud.razor                    # Top status bar: Hearts, Wave, Live WPM, Accuracy, and Time
│   ├── ParticleCanvas.razor         # High-performance SVG layer for laser beams and explosion debris
│   └── VictoryModal.razor           # Victory celebration banner with rank computation (S+, S, A, B, C)
├── Layout/
│   └── MainLayout.razor             # Fullscreen cybernetic game shell
├── Models/
│   ├── BackspaceMode.cs             # Backspace behavior options (clear target vs. single character)
│   ├── BossEnemy.cs                 # Subclass of Enemy holding complete sentence and word queues
│   ├── Difficulty.cs                # Easy, Medium, Hard enum
│   ├── DifficultyConfig.cs          # Speed scaling, word length constraints, spawn rates & boss timers
│   ├── EndlessHighScore.cs          # Leaderboard entry and submission result DTOs
│   ├── Enemy.cs                     # Enemy base entity with coordinates, typing state, and health
│   ├── EnemyType.cs                 # Scout, Drone, Cruiser, Glitch, Healer, and Boss classifications
│   ├── GameMode.cs                  # Normal and Endless game modes
│   ├── GameStats.cs                 # Live WPM, Peak WPM, Accuracy, Streak multiplier, and Score
│   └── Particle.cs                  # Explosion sparks, shockwaves, and turret laser beam structures
├── Pages/
│   ├── GameView.razor               # Primary interactive game canvas, input dispatcher, and render loop
│   └── NotFound.razor               # Fallback 404 page
├── Services/
│   ├── EndlessHighScoreService.cs   # HTTP client for fetching and submitting Endless leaderboard scores
│   ├── GameEngine.cs                # ~60 FPS PeriodicTimer game loop, collision detection, and wave logic
│   ├── SoundService.cs              # JSInterop wrapper for retro audio effects
│   └── WordBankService.cs           # Thematic cyber/tech dictionary and boss sentence catalog
├── Server/
│   ├── Services/
│   │   └── EndlessHighScoreRepository.cs # Npgsql repository (endless_leaderboard table, seeding, in-memory fallback)
│   ├── Program.cs                   # ASP.NET Core host serving Blazor WASM + /api/endless-leaderboard
│   └── VectorType.Server.csproj     # ASP.NET Core 9.0 server project
├── wwwroot/
│   ├── css/app.css                  # Caret blink, micro-shake animation, HUD fade, and scrollbars
│   ├── js/vector-audio.js           # Pure client-side Web Audio API synthesizer
│   └── index.html                   # Tailwind setup, font definitions, and audio bootstrap
├── Dockerfile                       # Multi-stage .NET 9 build and ASP.NET Core runtime container
├── Program.cs                       # Blazor WebAssembly service container registrations
└── VectorType.csproj                # .NET 9.0 Blazor WebAssembly client project
```

---

## Technical Highlights

### 1. High-Performance C# Game Loop (`GameEngine.cs`)
- Driven by `System.Threading.PeriodicTimer` operating at approximately 60 FPS (~16ms delta time ticks).
- Decoupled state updates from UI thread rendering:
  - Movement physics with sinusoidal wave deviations for agile `Scout` and `Glitch` entities.
  - Boundary threshold checking against the defense line ($Y = 88\%$).
  - Particle decay, shockwave expansion, and turret laser dissipation.

### 2. Multi-Tier Enemy Model
- **Scout**: Swift dart vessel, high velocity, short 3-4 letter keywords.
- **Drone**: Balanced hexagonal drone, medium velocity, standard vocabulary.
- **Cruiser**: Armored warship, heavier hull, long complex words.
- **Glitch**: Erratically oscillating matrix drone with technical vocabulary.
- **Healer**: Restores fractional hull integrity when destroyed.
- **Boss (`BossEnemy`)**: Flagship dreadnought containing structured word queues and sentence progression tracking.

### 3. Global Endless Leaderboard (`Server/`)
- **Table**: `endless_leaderboard` (`id`, `player_name`, `score`, `wpm`, `created_at`), automatically created and seeded with 5 starter scores (`900` to `4,800` pts) on startup if empty.
- **Endpoints**:
  - `GET /api/endless-leaderboard` returns the top 5 scores.
  - `POST /api/endless-leaderboard` inserts a completed Endless run and returns the updated top 5.
- **Local Fallback**: When `DATABASE_URL` is not set, `EndlessHighScoreRepository` uses an in-memory top 5 list so the app runs locally without PostgreSQL.

### 4. Client-Side Web Audio Synthesizer (`vector-audio.js`)
Zero external MP3/WAV dependencies. Uses native browser `AudioContext` to generate:
- Custom oscillator laser sweeps ($1100\text{Hz} \to 220\text{Hz}$).
- Dual-layer filtered white noise explosion bursts and sub-bass impact thuds.
- Metallic shield deflection chimes and bass alert klaxons.
- Multi-tone 80s synth victory arpeggios ($C \to E \to G \to C$).

---

## Running the Project

### Prerequisites
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

### Local Development
1. Clone the repository:
   ```bash
   git clone https://github.com/flurgerburger/VectorType.git
   cd VectorType
   ```
2. Run the ASP.NET Core host (serves both the Blazor WebAssembly client and leaderboard API):
   ```bash
   dotnet run --project Server/VectorType.Server.csproj
   ```
   Optionally set `DATABASE_URL` to a PostgreSQL connection string (`postgresql://...`); if omitted, the server uses the seeded in-memory leaderboard.

### Deploying on Railway
1. Attach a **PostgreSQL** service to your Railway project.
2. Set `DATABASE_URL` on the app service to `${{Postgres.DATABASE_URL}}`.
3. Deploy using the included `Dockerfile`, which builds `Server/VectorType.Server.csproj` and binds to Railway's `PORT` environment variable.

### Hotkeys & Controls
- **Keystrokes `A`-`Z`**: Automatically locks onto and neutralizes targeted enemies.
- **`Space` / `Enter`**: Advances words in boss sentence sequences.
- **`Backspace`**: Releases target lock to switch to another incoming hostile.
- **`Escape`**: Pauses the game.
- **Return to Main Menu**: Available in the pause overlay and top HUD at any time.

---

## License
MIT License. Built with .NET Blazor WebAssembly and ASP.NET Core.
