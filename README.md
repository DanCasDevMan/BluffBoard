# BluffBoard 🤥

A party bluffing game for 3–20 players, in the same room or remote. Each player uses their own phone or laptop.

1. Everyone gets the same strange question ("What is a *taradiddle*?").
2. Each player writes a fake answer that sounds true.
3. All the lies are mixed with the real answer, and everyone votes for the one they think is true.
4. **+1000** for finding the truth, **+500** for every player your lie fooled. The last round counts double.

In the lobby, players can add **office questions** ("Before joining us, Ana worked as a _____"), with the true answer. These play before the built-in prompts.

## Stack

| Part   | Tech                                         | Folder                         |
| ------ | -------------------------------------------- | ------------------------------ |
| Client | Angular 21 (standalone, signals, zoneless)   | `client/`                      |
| Server | ASP.NET Core 10 + SignalR                    | `server/BluffBoard.Server`     |
| Tests  | xUnit (game rules)                           | `server/BluffBoard.Server.Tests` |

The server keeps all game state in memory. After every change it sends each player **their own** `RoomView`, so nobody can see who wrote which lie before the reveal. Timers run on the server, and clients only show a countdown to the server's deadline.

```
Game/Room.cs         rules and state, no I/O (unit tested)
Game/GameService.cs  locking, phase timers, sends views to players
Hubs/GameHub.cs      methods the client calls
Data/prompts.json    built-in questions (add more here)
```

## Run it

```powershell
cd server/BluffBoard.Server; dotnet run          # http://localhost:5092
cd client; npx ng serve --port 4300              # http://localhost:4300 (proxies /hubs to the server)
```

To play with phones on the office Wi-Fi, run the client with `npx ng serve --port 4300 --host 0.0.0.0` and open `http://<your-pc-ip>:4300`.

## Deploy (Render, free)

The `Dockerfile` builds one container that serves both the Angular app and the SignalR hub. `render.yaml` describes the service for Render.

1. Push this repo to GitHub.
2. In the [Render dashboard](https://dashboard.render.com), choose **New > Blueprint** and pick the repo. Render builds the container.
   - The live service was created from the repo's public URL, so pushes don't redeploy automatically. After a push, use **Manual Deploy > Deploy latest commit** on the service. To get automatic deploys, give Render's GitHub app access to this repo.
3. Share the URL: **https://bluffboard.onrender.com**. The lobby's QR code and invite link use it automatically.

Things to know about the free plan:

- The service sleeps after 15 idle minutes. The first visit after that takes about a minute to wake it up, so open it a minute before you play.
- Rooms live in memory, so a redeploy or restart ends any running game.

```powershell
cd server; dotnet test
```
