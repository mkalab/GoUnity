# CODING_RULES.md

## Quy tắc bắt buộc

### 1. Không hardcode IP/host
```csharp
// ❌ SAI
[SerializeField] private string baseUrl = "http://192.168.1.61:5156";

// ✅ ĐÚNG
private string baseUrl => ServerConfig.Instance.HttpBaseUrl;
```

### 2. Không dùng PlayerPrefs trực tiếp
Tất cả persistent data đi qua `SaveManager`:
```csharp
// ❌ SAI
PlayerPrefs.SetFloat("MusicVolume", value);

// ✅ ĐÚNG
SaveManager.Instance.Data.musicVolume = value;
SaveManager.Instance.Save();
```

### 3. Không gọi AudioManager trực tiếp
```csharp
// ❌ SAI
AudioManager.Instance.PlaySFX(stonePlacedSound);

// ✅ ĐÚNG
sfxChannel.RaiseEvent(stonePlacedSound);
```

### 4. Không dùng SceneManager.LoadScene trực tiếp
```csharp
// ❌ SAI
SceneManager.LoadScene("Size9");

// ✅ ĐÚNG
NavigationManager.Instance.NavigateTo(SceneId.Size9);
```

**Ngoại lệ duy nhất:** `AccountSceneController.ProceedToReturnScene()` dùng `NavigationManager.NavigateTo` (đã đúng). Scene Account phải là điểm trong history, không phải root.

### 5. Không viết SQL trong GoWebSocketHandler
```csharp
// ❌ SAI
using var conn = db.Open();
await conn.ExecuteAsync("INSERT INTO moves ...", ...);

// ✅ ĐÚNG
await matchRepo.SaveMoveAsync(matchId, moveNumber, isBlack, col, row, blackMs, whiteMs);
```

### 6. BoardSize ↔ SceneId phải qua SceneHelper
```csharp
// ❌ SAI — duplicate logic
int size = sceneId switch { SceneId.Size9 => 9, ... };

// ✅ ĐÚNG
int size = SceneHelper.GetBoardSizeFromSceneId(sceneId);
SceneId id = SceneHelper.GetSceneIdFromBoardSize(boardSize);
```

### 7. Back button ẩn/hiện bằng CanvasGroup, không SetActive
```csharp
// ❌ SAI — script trong object bị disabled sẽ mất event subscription
gameObject.SetActive(false);

// ✅ ĐÚNG
_canvasGroup.alpha = 0f;
_canvasGroup.blocksRaycasts = false;
_canvasGroup.interactable = false;
```

Lý do: `BackButtonController` subscribe `OnBackLockChanged`. Nếu dùng `SetActive(false)` thì `OnDisable()` hủy subscription → không bao giờ hiện lại được.

### 8. UnlockBack không được gọi trong HandleSceneLoaded
```csharp
// ❌ SAI — race condition với GameManager.Start() gọi LockBack()
private void HandleSceneLoaded(Scene scene, LoadSceneMode mode) {
    UnlockBack(); // có thể undo LockBack của GameManager ngay sau đó
}

// ✅ ĐÚNG — chỉ GameManager.EndGame() và GameManager.OnDestroy() gọi UnlockBack()
```

### 9. Online match: không tự EndGame khi resign — chờ server
```csharp
// ❌ SAI
if (IsOnlineMatch) EndGame("W+R"); // 2 client tự kết thúc có thể lệch nhau

// ✅ ĐÚNG
if (IsOnlineMatch) NetworkManager.Instance.SendResign(); // chờ server broadcast game_over
```

### 10. FetchProfile: chỉ xóa UserId khi 404, không phải mọi lỗi
```csharp
// ❌ SAI — xóa account khi server tạm down
if (req.result != UnityWebRequest.Result.Success) {
    PlayerPrefs.DeleteKey("go_user_id");
}

// ✅ ĐÚNG
if (req.responseCode == 404) {
    // Thực sự không tồn tại → xóa
} else {
    // Lỗi mạng/server → giữ nguyên, thông báo lỗi
}
```

---

## Patterns phổ biến

### Singleton MonoBehaviour (chuẩn)
```csharp
void Awake() {
    if (Instance != null) { Destroy(gameObject); return; }
    Instance = this;
    DontDestroyOnLoad(gameObject);
}
```

### Subscribe/Unsubscribe events (chuẩn)
```csharp
void OnEnable()  { SomeManager.Instance.OnEvent += Handler; }
void OnDisable() { SomeManager.Instance.OnEvent -= Handler; }
```

Với null-check nếu singleton có thể chưa tồn tại:
```csharp
void OnEnable() {
    if (SomeManager.Instance != null)
        SomeManager.Instance.OnEvent += Handler;
}
```

### Coroutine với callback
```csharp
StartCoroutine(AccountManager.Instance.CreateNewAccount(username,
    onSuccess: (profile, passcode) => { ... },
    onFail:    error => { ... }));
```

### MainThread dispatch (từ WebSocket thread về Unity)
```csharp
// Trong NetworkManager.HandleMessage (chạy trên WS thread)
MainThread.Run(() => OnMatchFound?.Invoke(data));
```

### Timer GoQuest: clamp trước, cộng increment sau
```csharp
// Lý do: elapsed có thể > remaining do lag. Nếu không clamp, giá trị âm
// truyền vào ScheduleTimeout → Task.Delay(0) → timeout ngay lập tức.
state.BlackMainMs = Math.Max(0, state.BlackMainMs - elapsedMs);
state.BlackMainMs += state.IncrementMs;
```

---

## Conventions đặt tên

| Context | Convention | Ví dụ |
|---------|-----------|-------|
| Private fields | `_camelCase` | `_state`, `_history` |
| Public properties | `PascalCase` | `IsReady`, `Profile` |
| Events | `OnPascalCase` | `OnAccountReady`, `OnMatchFound` |
| Coroutines | `PascalCase` | `FetchProfile`, `PushAvatarToServer` |
| Static helper | `PascalCase` | `SceneHelper.GetSceneIdFromBoardSize` |
| ScriptableObject asset | `SoundData_StonePlaced`, `AvatarData_Hikaru` |
| Scene names | Khớp đúng với `SceneId` enum | `"MainMenu"`, `"Size9"` |

---

## Những thứ KHÔNG làm

- **Không** thêm `[System.Serializable]` lên ScriptableObject (vô nghĩa)
- **Không** dùng `using static UnityEngine.Random` rồi gọi `Random.Range` (xung đột với `System.Random`)
- **Không** dùng `GetClip()` 2 lần trong cùng 1 âm thanh (random variation → ra clip khác nhau)
- **Không** `SceneManager.LoadScene` từ trong hàm button click (bỏ qua back stack)
- **Không** gọi `InitNewGame()` nhiều lần trong online match (sẽ reset board cục bộ, server không biết)
- **Không** tự validate move nhận từ đối thủ rồi reject (sẽ desync với server) — chỉ log warning
- **Không** `ApplyOpponentMove` mà không kiểm tra `state.IsGameOver`
- **Không** có 2 timer (client + server) race nhau kết thúc ván — client không tự EndGame khi timeout
- **Không** để `TextMeshProUGUI` reference trong data class (nên là `string`, để UIController gán)

---

## Thứ tự Script Execution Order (Bootstrap)

```
SaveManager     (phải đọc được dữ liệu trước mọi thứ)
ServerConfig    (AccountManager cần HttpBaseUrl)
AccountManager  (Start() đọc SaveManager.Data.userId)
NetworkManager
AvatarRegistry
AudioManager
NavigationManager
```

Đặt trong **Project Settings → Script Execution Order** hoặc đảm bảo thứ tự component trong Inspector của Bootstrap GameObject.
