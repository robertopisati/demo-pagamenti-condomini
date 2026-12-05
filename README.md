# Gestione dei pagamenti condominiali

**Condo Payment Manager** è un proof of concept per la gestione delle fatture condominiali, l'esecuzione di pagamenti simulati e la comunicazione degli esiti.

![.NET 10 LTS](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-512BD4)
![SQL Server 2025](https://img.shields.io/badge/SQL%20Server-2025-A91D22)
![Zensical](https://img.shields.io/badge/Documentazione-Zensical-2563EB)

## Introduzione e obiettivi

Il progetto esplora il flusso che va dalla registrazione di una fattura all'esito di un pagamento. La dimostrazione prevista usa un portale web responsive e un processo avviabile da terminale. L'obiettivo è mostrare come distinguere approvazione, esecuzione ed esito del pagamento, prevenire movimenti duplicati e conservare uno storico consultabile.

## Funzionalità previste

- Consultazione di condomini e fornitori, registrazione delle fatture e approvazione esplicita del pagamento.
- Elaborazione da terminale delle disposizioni autorizzate e giunte a scadenza, tramite un provider simulato persistente.
- Riconciliazione degli esiti incerti e protezione dai duplicati in caso di richieste ripetute o concorrenti.
- Consultazione dello storico e aggiornamenti delle notifiche nelle viste desktop e mobile.

## Documentazione

- [Sito della documentazione su GitHub Pages](https://robertopisati.github.io/demo-pagamenti-condomini/)

## Stack tecnologico

| Area | Tecnologie |
|---|---|
| Applicazione prevista | C#, .NET 10 LTS, ASP.NET Core Web API, Blazor WebAssembly, REST e SignalR |
| Persistenza | Entity Framework Core 10, SQL Server 2025 Standard Developer e Docker Compose |
| Elaborazione prevista | Worker CLI .NET |
| Test | xUnit |
| Documentazione | Markdown, Mermaid, Zensical, Python 3.14.5 e GitHub Actions |

## Stato del progetto

Il repository contiene le specifiche funzionali e architetturali, il sito documentale e il livello dati con migrazione iniziale, dati sintetici e test. API, Worker CLI e interfaccia web sono previsti nelle milestone successive.

## Getting Started

### Database locale

Servono l’SDK .NET 10 e Docker con Compose e container Linux. Su Windows si può usare Docker Desktop con WSL 2. Da PowerShell, copia `.env.example` in `.env`. Dopo aver accettato la licenza SQL Server per sviluppo e test, imposta `ACCEPT_EULA=Y` e scegli una password locale robusta per `MSSQL_SA_PASSWORD`. Il file `.env` è escluso da Git.

```powershell
docker compose up -d --wait
dotnet tool restore
```

Il database risponde su `127.0.0.1:14333` per impostazione predefinita. Imposta la stringa di connessione nella sessione PowerShell, scegliendo lo stesso valore di `MSSQL_PORT` e la password salvata in `.env`. `TrustServerCertificate` è previsto per il certificato del container locale.

```powershell
$dbPassword = Read-Host 'Password SQL Server in .env' -AsSecureString
$dbPort = 14333
$dbConnection = [System.Data.Common.DbConnectionStringBuilder]::new()
$dbConnection['Server'] = "127.0.0.1,$dbPort"
$dbConnection['Database'] = 'CondoPaymentManager'
$dbConnection['User ID'] = 'sa'
$dbConnection['Password'] = [System.Net.NetworkCredential]::new('', $dbPassword).Password
$dbConnection['Encrypt'] = 'True'
$dbConnection['TrustServerCertificate'] = 'True'
$env:ConnectionStrings__CondoPaymentManager = $dbConnection.ConnectionString
$env:CONDO_SQLSERVER_TEST_CONNECTION = $dbConnection.ConnectionString

dotnet ef database update --project src/CondoPaymentManager.Infrastructure
dotnet test
```

La migrazione popola un amministratore, due condomini, due fornitori e due fatture sintetiche senza disposizioni autorizzate. Una seconda applicazione della migrazione non duplica i dati. I test di integrazione creano e rimuovono database temporanei con nomi univoci e richiedono un account in grado di crearli ed eliminarli. Senza `CONDO_SQLSERVER_TEST_CONNECTION` vengono eseguiti i soli test unitari. `docker compose down` ferma il servizio e conserva il volume.

Per leggere la documentazione su GitHub, parti dalla [panoramica](docs/index.md). Per consultare il sito in locale, apri PowerShell nella cartella del repository.

### Prerequisiti e anteprima locale

Serve Python 3.14.5. Se hai già un ambiente `.venv` per il progetto, riutilizzalo e passa al secondo blocco. Altrimenti, indica il percorso del tuo interprete Python 3.14.5. L'esempio usa il percorso predefinito per un'installazione Windows per utente.

```powershell
$docsPython = Join-Path $env:LOCALAPPDATA 'Programs\Python\Python314\python.exe'
& $docsPython --version
& $docsPython -m venv .venv
```

```powershell
.\.venv\Scripts\python.exe -m pip install -r requirements-docs.txt
.\.venv\Scripts\zensical.exe serve
```

Apri <http://localhost:8000>. Per compilare la documentazione, esegui `.\.venv\Scripts\zensical.exe build --clean --strict`.

## Limitazioni del PoC

Il perimetro dimostrativo prevede un amministratore, dati sintetici e una disposizione integrale in euro per fattura. Sono escluse integrazioni bancarie, movimentazioni reali, pagamenti parziali e contabilità completa. Il PoC è destinato a un ambiente locale e non è idoneo all'uso in produzione.
