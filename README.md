# Go Unity

Go Unity is a Unity-based online Go game project with an ASP.NET Core backend for real-time matchmaking and gameplay.

## Features
- Multiplayer Go gameplay flow
- Real-time communication over WebSockets
- Avatar and profile-related UI screens
- Server-side game state and move validation

## Tech Stack
- Unity
- C#
- ASP.NET Core
- SignalR / WebSockets
- PostgreSQL + Npgsql
- Dapper

## Project Structure
- Go_unity/: Unity client project
- GoServer/: ASP.NET Core backend service

## Installation
1. Open the Unity project from Go_unity/.
2. Restore the .NET dependencies for GoServer.
3. Copy GoServer/appsettings.Development.json.example to GoServer/appsettings.Development.json and update the connection string locally.
4. Create a local PostgreSQL database and configure your connection string.

## Running
- Start the backend:
  - dotnet run --project GoServer/GoServer.csproj
- Open the Unity project and run the desired scene from the editor.

## Security Notes
Do not commit secrets, passwords, or production connection strings. Use user secrets, environment variables, or a local development-only config file.

## Roadmap
- Improve matchmaking and room management
- Add authentication and accounts
- Add automated tests and CI/CD
- Polish the Unity UI and game flow
