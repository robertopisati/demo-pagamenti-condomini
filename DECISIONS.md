# Decisioni tecniche

Decisioni approvate e riferimenti agli ADR del PoC.

| ID | Decisione | Motivazione |
|---|---|---|
| D01 | .NET 10 / C# | Stack unico e semplicità |
| D02 | Monolite modulare e CLI separata | Pochi deploy, responsabilità distinte |
| D03 | SQL Server 2025 Standard Developer + EF Core/SQL Server | Integrità relazionale, transazioni, familiarità Microsoft; alternativa PostgreSQL documentata in ADR-0003 |
| D04 | Blazor WebAssembly hosted come asset della API | UI responsive, REST e SignalR; niente server UI separato |
| D05 | Mock provider persistente in SQL Server 2025 | Simulazione riproducibile anche tra processi |
| D06 | Tabella Jobs persistente | Niente broker nel POC |
| D07 | SignalR con polling delle notifiche pendenti lato API | Il Worker persiste le notifiche con l’esito. Il dispatcher seleziona per `DispatchedAt` nullo e il portale recupera lo storico via REST. |
| D08 | Zensical + GitHub Pages con pubblicazione automatica da `main` | Documentazione statica e Mermaid, con verifica delle modifiche nelle pull request |
| D09 | Autenticazione con ASP.NET Core Identity e JWT Bearer | Policy API e tracciabilità delle operazioni. M8.1 sostituisce la credenziale pubblica con provisioning esterno. Vedere [ADR-0004](docs/adr/0004-authentication.md). |
| D10 | Importi EUR, decimal, timestamp UTC | Precisione e consistenza |
| D11 | Compose dimostrativo separato, immagini compilate dai sorgenti e migrazione a esecuzione unica | Il profilo demo isola rete, volume e credenziali dal profilo SDK. La migrazione usa l’immagine dell’API e termina prima del servizio HTTPS. Il Worker usa la propria immagine e parte su richiesta. |
| D12 | Secondo fattore obbligatorio con Identity, TOTP e recupero monouso | Protezione dei token a riposo e serializzazione SQL per account, senza cookie o nuovi servizi. Vedere [ADR-0005](docs/adr/0005-totp.md). |
| D13 | RBAC Identity con due ruoli, MFA e notifiche personali | Il single-tenant semplifica il PoC. Uno studio gestisce tutti i condomini. Nessuna segregazione obbligatoria dei compiti. [ADR-0006](docs/adr/0006-authorization.md). |
| D14 | PDF immutabile e verifica PAdES tramite simulatore HTTPS con PKI demo e CRL locale | Una verifica positiva abilita l’approvazione e genera la notifica personale già prevista da M8.2. Nessuna modifica al processo di pagamento. [ADR-0007](docs/adr/0007-document-validation.md). |

Il perimetro dimostrativo esclude F24, carte, lending e contabilità completa.
