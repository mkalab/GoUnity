# PROJECT_CONTEXT.md

## Tổng quan

**Tên dự án:** GoRu (working title)
**Loại:** Mobile game cờ vây (Go) — clone ý tưởng từ GoQuest
**Mục tiêu:** App chơi cờ vây online trên điện thoại, ghép trận nhanh, UX đơn giản như GoQuest

## Tech Stack

### Client
- **Engine:** Unity (C#)
- **UI:** Unity uGUI (Canvas-based, không dùng UI Toolkit)
- **WebSocket:** NativeWebSocket package
- **Serialization:** `JsonUtility` (Unity built-in) — không dùng Newtonsoft
- **Audio:** Unity AudioMixer + custom pool + ScriptableObject event channels

### Backend
- **Framework:** ASP.NET Core (Minimal hosting)
- **Protocol:** REST (HTTP) cho account + raw WebSocket cho gameplay realtime
- **ORM:** Dapper (micro-ORM, viết SQL tường minh)
- **Database:** PostgreSQL
- **DI:** ASP.NET Core built-in DI

## Môi trường

```
Server dev: http://192.168.1.61:5156   (LAN local)
WebSocket:  ws://192.168.1.61:5156/ws/game
DB:         PostgreSQL local, database = "goru"
```

IP/host được tập trung tại `ServerConfig` MonoBehaviour trên Bootstrap GameObject — không hardcode rải rác.

## Cấu trúc thư mục (Unity)

```
Assets/
  Scripts/
    Core/           — GameManager, BoardState, MoveValidator, GameHistory, GameState
    Network/        — NetworkManager, MainThread
    Account/        — AccountManager, SaveManager, ServerConfig
    Navigation/     — NavigationManager, EdgeSwipeBackHandler, BackButtonController
    Audio/          — AudioManager, AudioSettingsController, SoundEventChannel, SoundData
    Avatar/         — AvatarData (SO), AvatarRegistry, AvatarButton
    SceneControllers/ — per-scene UI controllers
    Utility/        — SceneHelper, OnScreenDebugLog, CircularLoading
    Data/           — MatchData, MatchFoundData, PlayerData, GameSession
```

## Cấu trúc thư mục (Backend — GoServer)

```
GoServer/
  Controllers/    — AccountController
  Hubs/           — GoWebSocketHandler
  Services/       — UserService, MatchmakingService, GameStateService, MatchRepository
  Data/           — Database.cs
  Models/         — Models.cs (DTOs, records)
  BoardState.cs   — Copy logic Go thuần C# (dùng chung với Unity)
  MoveValidator.cs
```

## Triết lý thiết kế

1. **Anonymous-first**: Không cần email/password. Tài khoản tạo bằng username tự chọn, bảo mật bằng Passcode 16 ký tự (format XXXX-XXXX-XXXX-XXXX).
2. **Server-authoritative**: Server validate mọi nước đi, không tin client.
3. **Decoupled audio**: Không component nào gọi `AudioManager` trực tiếp — tất cả qua `SoundEventChannel` (ScriptableObject event).
4. **Single save blob**: `SaveManager` lưu toàn bộ local data thành 1 JSON duy nhất trong PlayerPrefs (`go_save_v1`).
5. **Centralized mapping**: `SceneHelper` là nơi duy nhất chứa logic `boardSize ↔ SceneId`.
