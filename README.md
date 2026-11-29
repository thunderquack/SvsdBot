# SvsdBot

Telegram inline bot which makes swaston from a word.

## Build and test

Install the .NET 11 SDK specified in `global.json`.

```sh
dotnet test SvsdBot.slnx -c Release --collect:"XPlat Code Coverage"
dotnet publish SvsdBot/SvsdBot.csproj -c Release -p:PublishProfile=FolderProfile
```

## Run with Docker Compose

Copy the contents of `SvsdBot/bin/publish` to the deployment directory.
Set `BotConfiguration__BotToken` in the shell environment or in a local `.env`
file in that directory. Enable inline mode for the bot in BotFather, then run
these commands from the deployment directory.

```sh
docker compose config --quiet
docker compose up -d --build
```

Keep the previous published directory available along with its Dockerfile and
Compose configuration for rollback.
