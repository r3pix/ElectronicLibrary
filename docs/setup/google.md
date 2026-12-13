# Konfiguracja Google: logowanie i synchronizacja nut

Instrukcja krok po kroku, jak przygotować Google Cloud i aplikację, żeby działały:

- **logowanie kontem Google** (każde konto Google może się zalogować i dostaje rolę Czytelnik);
- **synchronizacja nut z Dysku Google** po linku do folderu (bez konta serwisowego).

Wszystko robisz raz. Wystarczy prywatne konto Google i nic to nie kosztuje: Google nie pobiera opłat za logowanie
ani za Drive API w takiej skali.

---

## Część 1. Projekt w Google Cloud

1. Wejdź na <https://console.cloud.google.com> i zaloguj się kontem, które ma być właścicielem projektu.
   > Projekt będzie przypięty do tego konta. Jeśli stracisz do niego dostęp, logowanie w aplikacji przestanie działać.
   > Dlatego warto od razu dodać drugą osobę jako współwłaściciela (krok 4) albo założyć osobne konto „biblioteczne”.
2. Na górnym pasku kliknij listę projektów, a potem **New project**.
   - Nazwa: np. `Elektroniczna Biblioteka`.
   - Organization / Location: zostaw „No organization”.
   - Kliknij **Create** i upewnij się, że nowy projekt jest wybrany na górnym pasku.
3. Przy pierwszym wejściu Google może poprosić o akceptację warunków korzystania. Konto rozliczeniowe (billing)
   **nie jest potrzebne**.
4. (Zalecane) Drugi właściciel: menu ☰ → **IAM & Admin** → **IAM** → **Grant access**. Wpisz mail drugiej osoby,
   wybierz rolę **Owner** i zapisz.

---

## Część 2. Logowanie kontem Google

### 2.1. Ekran zgody (Google Auth Platform)

To ekran, który użytkownik widzi przy pierwszym logowaniu („Elektroniczna Biblioteka chce uzyskać dostęp do…”).

1. Menu ☰ → **Google Auth Platform** (w starszym wyglądzie konsoli: **APIs & Services** → **OAuth consent screen**).
2. Kliknij **Get started** i wypełnij kreator:
   - **App information**
     - *App name*: nazwa widoczna dla użytkowników, np. `Elektroniczna Biblioteka`.
     - *User support email*: adres widoczny dla użytkowników na ekranie zgody. Lista pokazuje Twój mail i grupy, którymi
       zarządzasz. Jeśli nie chcesz pokazywać prywatnego adresu, użyj osobnego konta do całego projektu.
   - **Audience**: wybierz **External**. Typ „Internal” jest tylko dla firm z Google Workspace.
   - **Contact information**: mail, na który Google wyśle ewentualne powiadomienia o projekcie (nie jest widoczny dla
     użytkowników).
   - Zaakceptuj zasady i kliknij **Create**.
3. **Data Access** (zakresy): nic nie dodawaj. Aplikacja używa tylko podstawowych danych (`openid`, `email`,
   `profile`), które logowanie Google daje zawsze.
4. **Audience** → **Publishing status**: kliknij **Publish app** i potwierdź, żeby status zmienił się na **In production**.
   - W trybie *Testing* zalogować się mogą tylko osoby dopisane jako *Test users* (maks. 100). Skoro każde konto
     Google ma mieć dostęp, aplikacja musi być w produkcji.
   - Przy samych podstawowych zakresach Google nie wymaga weryfikacji aplikacji, więc publikacja jest natychmiastowa.

### 2.2. Klient OAuth (client id)

1. **Google Auth Platform** → **Clients** → **Create client** (w starszym wyglądzie: **APIs & Services** →
   **Credentials** → **Create credentials** → **OAuth client ID**).
2. *Application type*: **Web application**.
3. *Name*: np. `Elektroniczna Biblioteka – web`. Ta nazwa jest widoczna tylko w konsoli.
4. **Authorized JavaScript origins**: dodaj oba adresy (Google wymaga obu przy testach lokalnych):
   - `http://localhost`
   - `http://localhost:4200`

   Po wdrożeniu dopiszesz tu adres produkcyjny aplikacji (np. `https://biblioteka.example.com`).
5. **Authorized redirect URIs**: zostaw puste. Przycisk Google działa w okienku i nie używa przekierowań.
6. Kliknij **Create**. Skopiuj **Client ID** (kończy się na `.apps.googleusercontent.com`).
   - **Client secret nie jest potrzebny**: aplikacja nigdzie go nie używa, więc go nie zapisuj.
   - Client ID nie jest tajny, bo i tak trafia do kodu strony.

> Zmiany w klientach OAuth (np. nowe adresy origin) potrafią zacząć działać dopiero po kilku minutach.

### 2.3. Ustawienia w aplikacji

Komendy uruchamiasz w katalogu głównym repozytorium. Ustawienia trafiają do *user secrets* AppHosta, czyli do pliku
na Twoim komputerze poza repozytorium. Aspire przekazuje je do API.

1. Client ID dla API (API sprawdza, czy token Google został wystawiony dla naszej aplikacji):

   ```bash
   dotnet user-secrets set "Auth:GoogleClientId" "TWOJ-CLIENT-ID.apps.googleusercontent.com" --project aspire/ElectronicLibrary.AppHost
   ```

2. Pierwszy administrator: konto z tym mailem dostanie rolę Admin przy logowaniu. Kolejnych adminów nadasz już na
   stronie **Użytkownicy** w aplikacji albo w bazie.

   ```bash
   dotnet user-secrets set "Auth:AdminEmails:0" "twoj.mail@gmail.com" --project aspire/ElectronicLibrary.AppHost
   ```

   Kolejne adresy dodajesz jako `Auth:AdminEmails:1`, `Auth:AdminEmails:2` itd.

3. Ten sam Client ID dla strony: w pliku `client/src/environments/environment.development.ts` wpisz go w
   `googleClientId`:

   ```ts
   googleClientId: 'TWOJ-CLIENT-ID.apps.googleusercontent.com'
   ```

   Ten plik jest w repozytorium. Client ID nie jest tajny, więc można go zacommitować.

---

## Część 3. Synchronizacja nut z Dysku (po linku)

Aplikacja czyta folder dokładnie tak, jak widzi go osoba z linkiem, bez logowania się na żadne konto. Google wymaga
tylko, żeby każde zapytanie do Drive API było podpisane **kluczem API**. Klucz identyfikuje aplikację (i liczy jej
limity), ale sam niczego nie odblokowuje.

### 3.1. Sprawdź udostępnienie folderu

1. Otwórz folder z nutami na Dysku → **Udostępnij**.
2. W sekcji *Dostęp ogólny* musi być **Każda osoba mająca link**, z rolą **Przeglądający**.
3. Kliknij **Kopiuj link**. Link wygląda tak:
   `https://drive.google.com/drive/folders/<id>?resourcekey=<klucz>`.
   Część `resourcekey=…` jest ważna: bez niej Drive odmówi dostępu, bo folder był udostępniony przed 2021 rokiem.

### 3.2. Włącz Drive API i utwórz klucz API

1. W konsoli Google Cloud (ten sam projekt): menu ☰ → **APIs & Services** → **Library**.
2. Wyszukaj **Google Drive API**, otwórz i kliknij **Enable**.
3. **APIs & Services** → **Credentials** → **Create credentials** → **API key**. Skopiuj klucz.
4. Ogranicz klucz, żeby nie dało się go użyć do niczego innego:
   - kliknij nazwę klucza (lub **Edit API key**);
   - *Name*: np. `Drive sync`;
   - **API restrictions** → **Restrict key** → zaznacz tylko **Google Drive API**;
   - *Application restrictions*: zostaw **None** (klucz używa serwer, a nie przeglądarka);
   - **Save**.

### 3.3. Ustawienia w aplikacji

Link folderu też trzymaj poza repozytorium: kto ma link, ten ma dostęp do nut. W komendach używaj pojedynczych
cudzysłowów, bo link zawiera znaki `?` i `&`.

```bash
dotnet user-secrets set "GoogleDrive:FolderUrl" 'https://drive.google.com/drive/folders/<id>?resourcekey=<klucz>' --project aspire/ElectronicLibrary.AppHost
```

```bash
dotnet user-secrets set "GoogleDrive:ApiKey" 'TWOJ-KLUCZ-API' --project aspire/ElectronicLibrary.AppHost
```

Lokalnie synchronizacja rusza co 2 minuty (ustawienie `GoogleDriveSyncSchedule` w `AppHost.cs`).

---

## Część 4. Uruchomienie i sprawdzenie

1. Sprawdź, czy wszystkie ustawienia są zapisane:

   ```bash
   dotnet user-secrets list --project aspire/ElectronicLibrary.AppHost
   ```

   Powinny być cztery wpisy: `Auth:GoogleClientId`, `Auth:AdminEmails:0`, `GoogleDrive:FolderUrl`, `GoogleDrive:ApiKey`.
2. Uruchom Dockera (Docker Desktop), a potem backend:

   ```bash
   dotnet run --project aspire/ElectronicLibrary.AppHost
   ```

3. W drugim terminalu uruchom stronę:

   ```bash
   cd client && npm start
   ```

4. Otwórz <http://localhost:4200>:
   - Powinien być przycisk **Zaloguj się przez Google**. Zaloguj się kontem z `Auth:AdminEmails`.
   - Na pasku pojawi się link **Użytkownicy**, czyli strona do zarządzania rolami.
5. Synchronizacja: w panelu Aspire (adres w konsoli po starcie) otwórz logi zasobu `functions`. Po kilku minutach
   powinien pojawić się wpis `Google Drive sync: N files, N added, …`, a nuty zaczną pojawiać się w bibliotece.
   Miniatury i podglądy dochodzą stopniowo, maksymalnie 100 plików na jeden przebieg (każdy PDF jest raz pobierany,
   żeby wyrenderować podgląd). Przy 574 plikach to sześć przebiegów, czyli około 12 minut lokalnie.

---

## Część 5. Produkcja (na później)

- **Klient OAuth**: dopisz adres produkcyjny strony w *Authorized JavaScript origins*.
- **Strona**: wpisz Client ID w `googleClientId` w `client/src/environments/environment.ts`.
- **API** (ustawienia aplikacji w Azure):
  - `Auth__GoogleClientId`;
  - `Auth__AdminEmails__0` (opcjonalnie).
- **Functions** (ustawienia Function App):
  - `GoogleDrive__FolderUrl`;
  - `GoogleDrive__ApiKey`, najlepiej jako odwołanie do Key Vault;
  - `GoogleDriveSyncSchedule`, np. `0 */15 * * * *` (co 15 minut). Bez tego ustawienia host nie uruchomi funkcji
    synchronizacji.

---

## Gdy coś nie działa

| Objaw | Przyczyna i rozwiązanie |
| --- | --- |
| Zamiast przycisku: „Logowanie Google nie jest skonfigurowane” | Puste `googleClientId` w `environment.development.ts`. |
| Okienko Google: *Error 400: origin_mismatch* albo w konsoli przeglądarki *The given origin is not allowed* | Brak `http://localhost:4200` lub `http://localhost` w *Authorized JavaScript origins*. Po dodaniu odczekaj kilka minut. |
| Okienko Google: *Access blocked: … has not completed the Google verification process* | Aplikacja jest w trybie *Testing*: opublikuj ją (część 2.1, krok 4). |
| Po wybraniu konta: „Logowanie nie powiodło się” | API odrzuciło token. Najczęściej `Auth:GoogleClientId` w user secrets różni się od `googleClientId` na stronie albo API nie dostało ustawienia (uruchom ponownie AppHost po zmianie). |
| Zalogowany, ale strona „Brak dostępu” | Konto nie ma roli Czytelnik ani Admin. Nadaj ją na stronie **Użytkownicy** (jako admin) albo w bazie (`AspNetUserRoles`). |
| Brak linku **Użytkownicy** | Konto nie jest adminem: sprawdź `Auth:AdminEmails:0` (wielkość liter nie ma znaczenia) i zaloguj się ponownie. |
| Logi `functions`: *Google Drive sync skipped* | Brak `GoogleDrive:FolderUrl` lub `GoogleDrive:ApiKey`, albo link nie jest linkiem do folderu. |
| Logi `functions`: *403 … Google Drive API has not been used in project* | Drive API nie jest włączone w projekcie (część 3.2, krok 2). |
| Logi `functions`: *400 … API key not valid* albo *403 … API_KEY_SERVICE_BLOCKED* | Zły klucz albo ograniczony do innego API niż Google Drive API. |
| Logi `functions`: *404 … File not found* | W `GoogleDrive:FolderUrl` brakuje `resourcekey=…` albo folder nie jest udostępniony „każdej osobie mającej link”. |
