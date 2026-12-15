# Ręczne wdrożenie na Azure

Instrukcja krok po kroku, jak postawić całą aplikację na Azure komendami `az`. Uzasadnienie decyzji (dlaczego ACA,
Static Web Apps, darmowy SQL, managed identity) jest w `docs/plans/azure-deployment.md`. Później zastąpi to Bicep i
GitHub Actions, ale nazwy zasobów zostaną te same, więc nic nie trzeba będzie stawiać od nowa.

Koszt: około 5–10 USD miesięcznie, głównie za rejestr obrazów (ACR Basic).

> **Krok 0, zmiany w kodzie** (Dockerfile, buforowanie klucza SAS, konfiguracja Static Web Apps, CORS tylko lokalnie)
> jest już w repo. Oba obrazy budują się na Macu pod `linux/amd64`, a renderowanie PDF działa w obrazie Functions.

---

## 1. Przygotowanie

Potrzebujesz: Azure CLI (`brew install azure-cli`), Docker Desktop, Node.js i `sqlcmd` (`brew install sqlcmd`).

```bash
az login
```

```bash
az extension add --name containerapp --upgrade
```

```bash
for p in Microsoft.App Microsoft.OperationalInsights Microsoft.ContainerRegistry Microsoft.Sql Microsoft.Storage Microsoft.Web Microsoft.ManagedIdentity; do az provider register --namespace $p; done
```

Zmienne używane we wszystkich krokach. Wklej je w terminalu, a w nowym terminalu wklej je ponownie. Nazwy ACR,
Storage i serwera SQL muszą być unikalne w całym Azure, więc dopisz do nich swój sufiks (małe litery i cyfry).

```bash
SUFFIX=pn01                        # zmień na swój
RG=rg-elektroniczna-biblioteka
LOC=polandcentral
ACR=acrelib$SUFFIX
ST=stelib$SUFFIX
SQL_SERVER=sql-elib-$SUFFIX
DB=library
ID=id-elib
ENV=cae-elib
API_APP=ca-elib-api
FN_APP=ca-elib-functions
SWA=swa-elib
TAG=1.0.0                         # wersja obrazów, patrz krok 6
```

## 2. Grupa zasobów, tożsamość i rejestr obrazów

```bash
az group create -n $RG -l $LOC
```

Jedna tożsamość (managed identity) dla API i Functions. Dzięki niej aplikacje pobierają obrazy, czytają Storage i łączą
się z bazą bez żadnych haseł ani kluczy.

```bash
az identity create -n $ID -g $RG -l $LOC
```

```bash
ID_RID=$(az identity show -n $ID -g $RG --query id -o tsv)
ID_CLIENT=$(az identity show -n $ID -g $RG --query clientId -o tsv)
ID_PRINCIPAL=$(az identity show -n $ID -g $RG --query principalId -o tsv)
```

```bash
az acr create -n $ACR -g $RG -l $LOC --sku Basic
```

```bash
az role assignment create --assignee-object-id $ID_PRINCIPAL --assignee-principal-type ServicePrincipal --role AcrPull --scope $(az acr show -n $ACR --query id -o tsv)
```

> Nadanie roli potrafi działać dopiero po 1–2 minutach. Jeśli któryś krok dalej zgłosi brak uprawnień, odczekaj i powtórz.

## 3. Storage

```bash
az storage account create -n $ST -g $RG -l $LOC --sku Standard_LRS --kind StorageV2 --min-tls-version TLS1_2 --allow-blob-public-access false
```

```bash
az storage container create --account-name $ST -n assets
```

Tożsamość dostaje dostęp do blobów (pliki, miniatury, podpisy SAS) i kolejek (Functions trzyma w nich potwierdzenia
przetworzenia plików):

```bash
ST_ID=$(az storage account show -n $ST -g $RG --query id -o tsv)
az role assignment create --assignee-object-id $ID_PRINCIPAL --assignee-principal-type ServicePrincipal --role "Storage Blob Data Owner" --scope $ST_ID
az role assignment create --assignee-object-id $ID_PRINCIPAL --assignee-principal-type ServicePrincipal --role "Storage Queue Data Contributor" --scope $ST_ID
```

CORS na Storage ustawisz w kroku 8, kiedy będzie znany adres strony.

## 4. Baza danych (Azure SQL, darmowa oferta)

Serwer loguje tylko przez konta Microsoft Entra, bez haseł SQL. Administratorem jesteś Ty:

```bash
ME_ID=$(az ad signed-in-user show --query id -o tsv)
ME_NAME=$(az ad signed-in-user show --query userPrincipalName -o tsv)
```

```bash
az sql server create -n $SQL_SERVER -g $RG -l $LOC --enable-ad-only-auth --external-admin-principal-type User --external-admin-name "$ME_NAME" --external-admin-sid $ME_ID
```

Dostęp z usług Azure i z Twojego komputera (ten drugi tylko na czas kroku z `sqlcmd`):

```bash
az sql server firewall-rule create -g $RG -s $SQL_SERVER -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
```

```bash
MYIP=$(curl -s https://api.ipify.org); az sql server firewall-rule create -g $RG -s $SQL_SERVER -n MyComputer --start-ip-address $MYIP --end-ip-address $MYIP
```

Baza w darmowej ofercie (serverless, automatyczna pauza po wyczerpaniu darmowego limitu, więc bez opłat):

```bash
az sql db create -g $RG -s $SQL_SERVER -n $DB --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 --use-free-limit true --free-limit-exhaustion-behavior AutoPause
```

Użytkownik bazy dla tożsamości aplikacji. `db_owner` jest potrzebny, bo API przy starcie tworzy i aktualizuje tabele
(migracje EF):

```bash
sqlcmd -S tcp:$SQL_SERVER.database.windows.net,1433 -d $DB --authentication-method ActiveDirectoryDefault -Q "CREATE USER [$ID] FROM EXTERNAL PROVIDER; ALTER ROLE db_owner ADD MEMBER [$ID];"
```

> Jeśli `sqlcmd` sprawia kłopot, to samo zapytanie wykonasz w portalu: baza `library` → **Query editor**, logowanie
> kontem Microsoft Entra.

Na koniec usuń regułę dla swojego komputera:

```bash
az sql server firewall-rule delete -g $RG -s $SQL_SERVER -n MyComputer
```

Connection string (bez hasła, logowanie tożsamością):

```bash
SQL_CS="Server=tcp:$SQL_SERVER.database.windows.net,1433;Database=$DB;Authentication=Active Directory Managed Identity;User Id=$ID_CLIENT;Encrypt=True;"
```

## 5. Środowisko Container Apps i Static Web App

```bash
az containerapp env create -n $ENV -g $RG -l $LOC
```

Static Web Apps nie ma regionu Poland Central, więc trafia do West Europe:

```bash
az staticwebapp create -n $SWA -g $RG -l westeurope --sku Free
```

```bash
SWA_HOST=$(az staticwebapp show -n $SWA -g $RG --query defaultHostname -o tsv); echo $SWA_HOST
```

## 6. Obrazy: budowanie i wypychanie

Każde wdrożenie ma numer wersji `GŁÓWNA.MNIEJSZA.POPRAWKA`, np. `1.1.0`:

- **poprawka** (`1.1.0` → `1.1.1`): naprawa błędu, bez nowych funkcji;
- **mniejsza** (`1.1.0` → `1.2.0`): nowa funkcja;
- **główna** (`1.1.0` → `2.0.0`): duża zmiana, np. taka, po której starsza wersja nie zadziała z bazą.

Numer nadaje się commitowi jako tag gita, a skrypt odczytuje go i tak samo oznacza oba obrazy. Najpierw zacommituj
zmiany, potem:

```bash
git tag v1.0.0
```

```bash
git push origin v1.0.0
```

```bash
ACR=$ACR scripts/push-images.sh
```

Skrypt loguje się do rejestru, buduje oba obrazy i je wypycha. Nie zadziała, jeśli są niezacommitowane zmiany albo
commit nie ma tagu, i nigdy nie nadpisuje wersji, która już jest w rejestrze. Z którego commita powstał obraz, pokaże
`git show v1.0.0`.

> Mac z procesorem Apple buduje obrazy `linux/amd64`, bo na takich maszynach działa ACA. Dockerfile kompiluje kod
> natywnie, więc nie trwa to dłużej niż zwykle.

## 7. Aplikacje w Container Apps

### API

Wartości do uzupełnienia: client id Google (ten sam co lokalnie) i mail pierwszego administratora.

```bash
GOOGLE_CLIENT_ID=909155076739-m49cc00pj5t30d9ic2dnju1mdgssncdv.apps.googleusercontent.com
ADMIN_EMAIL=twoj.mail@gmail.com
```

```bash
az containerapp create -n $API_APP -g $RG --environment $ENV \
  --image $ACR.azurecr.io/elib-api:$TAG \
  --registry-server $ACR.azurecr.io --registry-identity $ID_RID --user-assigned $ID_RID \
  --ingress external --target-port 8080 \
  --min-replicas 0 --max-replicas 2 --cpu 0.5 --memory 1.0Gi \
  --secrets "sql=$SQL_CS" \
  --env-vars ASPNETCORE_ENVIRONMENT=Production AZURE_CLIENT_ID=$ID_CLIENT \
    ConnectionStrings__sqldb=secretref:sql \
    Storage__BlobServiceUri=https://$ST.blob.core.windows.net \
    Cors__AllowedOrigins__0=https://$SWA_HOST \
    Auth__GoogleClientId=$GOOGLE_CLIENT_ID Auth__AdminEmails__0=$ADMIN_EMAIL Auth__AllowGuests=true
```

```bash
API_HOST=$(az containerapp show -n $API_APP -g $RG --query properties.configuration.ingress.fqdn -o tsv); echo $API_HOST
```

Sprawdzenie: pierwsze zapytanie budzi aplikację i tworzy tabele w bazie, więc może potrwać kilkanaście sekund.

```bash
curl -s https://$API_HOST/api/auth/config
```

Powinno zwrócić `"allowGuests":true`.

### Functions

Link do folderu i klucz Drive API trafiają do sekretów aplikacji. Użyj pojedynczych cudzysłowów, bo link zawiera `?` i `&`.

```bash
DRIVE_FOLDER_URL='LINK-DO-FOLDERU-Z-RESOURCEKEY'   # ten sam co w user secrets: GoogleDrive:FolderUrl
DRIVE_API_KEY='TWOJ-KLUCZ-API'
```

```bash
az containerapp create -n $FN_APP -g $RG --environment $ENV \
  --image $ACR.azurecr.io/elib-functions:$TAG \
  --registry-server $ACR.azurecr.io --registry-identity $ID_RID --user-assigned $ID_RID \
  --min-replicas 1 --max-replicas 1 --cpu 0.5 --memory 1.0Gi \
  --secrets "sql=$SQL_CS" "drive-folder=$DRIVE_FOLDER_URL" "drive-key=$DRIVE_API_KEY" \
  --env-vars AZURE_CLIENT_ID=$ID_CLIENT \
    ConnectionStrings__sqldb=secretref:sql \
    Storage__BlobServiceUri=https://$ST.blob.core.windows.net \
    AzureWebJobsStorage__accountName=$ST AzureWebJobsStorage__credential=managedidentity AzureWebJobsStorage__clientId=$ID_CLIENT \
    blobs__blobServiceUri=https://$ST.blob.core.windows.net blobs__queueServiceUri=https://$ST.queue.core.windows.net \
    blobs__credential=managedidentity blobs__clientId=$ID_CLIENT \
    GoogleDrive__FolderUrl=secretref:drive-folder GoogleDrive__ApiKey=secretref:drive-key \
    "GoogleDriveSyncSchedule=0 */15 * * * *"
```

Functions nie ma ruchu z zewnątrz (brak `--ingress`) i działa zawsze w jednej kopii, bo timer synchronizacji musi się
budzić sam. Logi pierwszej synchronizacji:

```bash
az containerapp logs show -n $FN_APP -g $RG --follow --tail 50
```

Po kilku minutach powinien pojawić się wpis `Google Drive sync: 574 files, 574 added, …`. Pierwsze przetworzenie
miniatur i podglądów idzie po 100 plików na przebieg co 15 minut, więc trwa około półtorej godziny.

## 8. Strona (Static Web Apps)

1. W `client/src/environments/environment.ts` wpisz:

   ```ts
   apiBaseUrl: 'https://<wartość $API_HOST>',
   googleClientId: '909155076739-m49cc00pj5t30d9ic2dnju1mdgssncdv.apps.googleusercontent.com'
   ```

2. Zbuduj i wdróż:

   ```bash
   cd client && npm run build && cd ..
   ```

   ```bash
   npx @azure/static-web-apps-cli deploy ./client/dist/client/browser --deployment-token $(az staticwebapp secrets list -n $SWA -g $RG --query properties.apiKey -o tsv) --env production
   ```

3. CORS na Storage dla wgrywania plików prosto z przeglądarki:

   ```bash
   az storage cors add --account-name $ST --services b --methods GET PUT HEAD OPTIONS --origins https://$SWA_HOST --allowed-headers '*' --exposed-headers '*' --max-age 3600
   ```

4. Google: w konsoli Google Cloud → **Google Auth Platform** → **Klienty** → Twój klient → **Autoryzowane źródła
   JavaScriptu** dopisz `https://<wartość $SWA_HOST>` i zapisz. Zmiana działa po kilku minutach.

5. Otwórz `https://<wartość $SWA_HOST>`, zaloguj się kontem z `ADMIN_EMAIL` albo wejdź jako gość.

## 9. Kolejne wersje i powrót do poprzedniej

Nadaj commitowi nowy numer oraz zbuduj i wypchnij obrazy jak w kroku 6, potem podmień je w aplikacjach
(`TAG` to nowy numer, np. `TAG=1.1.0`):

```bash
az containerapp update -n $API_APP -g $RG --image $ACR.azurecr.io/elib-api:$TAG
```

```bash
az containerapp update -n $FN_APP -g $RG --image $ACR.azurecr.io/elib-functions:$TAG
```

Powrót do poprzedniej wersji: ta sama komenda z poprzednim tagiem. Listę tagów pokaże:

```bash
az acr repository show-tags -n $ACR --repository elib-api --orderby time_desc -o table
```

Stronę wdrażasz ponownie jak w kroku 8.2.

## Gdy coś nie działa

| Objaw | Co sprawdzić |
| --- | --- |
| Aplikacja nie startuje, w logach błąd pobierania obrazu | Rola `AcrPull` dla tożsamości (krok 2) i czy obraz z tym tagiem jest w ACR. |
| API: `Login failed for user '<token-identified principal>'` | Użytkownik bazy dla tożsamości (krok 4, `CREATE USER`) i `User Id` w connection stringu = client id tożsamości. |
| API lub Functions: `AuthorizationPermissionMismatch` przy blobach | Role na Storage (krok 3); po nadaniu odczekaj kilka minut. |
| Strona: błąd CORS przy zapytaniach do API | `Cors__AllowedOrigins__0` w API = dokładnie `https://` + `$SWA_HOST`, bez ukośnika na końcu. |
| Logowanie Google: `origin_mismatch` | Adres strony w źródłach JavaScriptu klienta OAuth (krok 8.4). |
| Odświeżenie podstrony (np. `/admin/users`) daje 404 | Brak `staticwebapp.config.json` w zbudowanej stronie (krok 0). |
| Brak miniatur, a w logach Functions błędy renderowania PDF | Natywne biblioteki PDF w obrazie Functions (krok 0, punkt o weryfikacji renderowania). |
