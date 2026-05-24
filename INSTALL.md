# Инструкция по запуску PermTransit

## Требования

Перед запуском убедитесь, что установлены:

1. **.NET 8 SDK** (версия 8.0 или выше)
   - Скачать: https://dotnet.microsoft.com/download/dotnet/8.0
   - После установки проверить: `dotnet --version` (должно быть 8.x.x)

2. **PostgreSQL 16**
   - Скачать: https://www.postgresql.org/download/windows/
   - При установке запомните пароль пользователя `postgres`
   - Убедитесь, что служба PostgreSQL запущена

## Шаг 1. Распаковка

Распакуйте архив `PermTransit.zip` в любую папку, например `C:\Projects\PermTransit`.

## Шаг 2. Настройка подключения к БД

Откройте файл `appsettings.json` в корне проекта и проверьте строку подключения:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=permtransit_dev;Username=postgres;Password=Qq31575432q"
  }
}
```

Измените `Password=Qq31575432q` на ваш пароль PostgreSQL, который вы указали при установке.

Если PostgreSQL установлен на нестандартном порту, измените `Port=5432` на нужный.

## Шаг 3. Запуск

Откройте терминал (PowerShell или Командная строка), используйте команду cd и пропишите папку в которой лежит проект, например: cd "C:\Projects\PermTransit".

Запустите проект:
 
```
dotnet run
```

При первом запуске:
- Автоматически скачаются все NuGet-пакеты
- Создастся база данных `permtransit_dev`
- Заполнятся тестовые данные (маршруты, водители, транспорт, рейсы)

Дождитесь строки вида:
```
Now listening on: http://localhost:5146
```

## Шаг 4. Открытие в браузере

Перейдите по адресу: **http://localhost:5146**

## Тестовые аккаунты

| Роль          | Логин                     | Пароль     |
|---------------|---------------------------|------------|
| Администратор | admin@perm.local          | Admin123!  |
| Диспетчер     | dispatcher@perm.local     | Disp123!   |
| Руководитель  | manager@perm.local        | Mngr123!   |
| Водитель      | driver@perm.local         | Driv123!   |

## Возможные проблемы

### PostgreSQL не запущен
Если при `dotnet run` ошибка подключения к БД, проверьте что служба работает:
```powershell
Get-Service postgresql*
```
Если статус не `Running`:
```powershell
Start-Service postgresql-x64-16
```

### Порт 5146 занят
Если порт занят другим приложением, измените его в файле `Properties/launchSettings.json`.

### Ошибка "dotnet не является командой"
Значит .NET SDK не установлен или не добавлен в PATH. Переустановите .NET 8 SDK и перезапустите терминал.
