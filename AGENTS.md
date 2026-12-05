# AGENTS.md — Direttive per gli agenti di sviluppo

## 1. Contesto e obiettivi

Il progetto `demo-pagamenti-condomini` (CondoPaymentManager) è un Proof of Concept indipendente per una piattaforma di gestione dei pagamenti condominiali e delle notifiche.

L'obiettivo è dimostrare competenze di analisi funzionale, progettazione architetturale e sviluppo software attraverso un'implementazione funzionante, coerente e proporzionata al perimetro dimostrativo.

Il progetto non è destinato all'utilizzo in produzione e non costituisce una proposta di sostituzione o modifica di piattaforme esistenti.

Prima di iniziare qualsiasi attività, leggere i seguenti documenti:

- `README.md`
- `CONTEXT.md`
- `DECISIONS.md`
- `ROADMAP.md`
- `HANDOFF.md`
- Le pagine pertinenti della directory `docs/`.
- Gli Architecture Decision Records (ADR) pertinenti.

La documentazione del repository costituisce la fonte di riferimento per i requisiti e le decisioni progettuali.

## 2. Stack tecnologico

Rispettare lo stack tecnologico concordato:

- Linguaggio: C#.
- Framework: .NET 10 LTS.
- Backend: ASP.NET Core Web API.
- Frontend: Blazor WebAssembly con layout responsive.
- Database: Microsoft SQL Server 2025 Standard Developer.
- ORM: Entity Framework Core.
- Comunicazione client-server: REST API.
- Notifiche in tempo reale: SignalR.
- Elaborazione differita: applicazione console .NET (Worker CLI).
- Integrazioni finanziarie: provider simulato persistente.
- Testing: xUnit.
- Infrastruttura locale: Docker Compose.
- Versionamento: Git e GitHub.
- CI/CD: GitHub Actions.
- Documentazione: Markdown, Zensical e GitHub Pages.
- Diagrammi: Mermaid.
- Python 3.14.5: esclusivamente per la generazione della documentazione.

Non sostituire tecnologie o introdurre nuove dipendenze significative senza una motivazione esplicita e preventiva approvazione.

## 3. Principi architetturali

Adottare un'architettura a monolite modulare, con una chiara separazione delle responsabilità tra i componenti.

- Mantenere separati presentazione, logica applicativa, dominio e infrastruttura.
- Condividere la logica di business tra API e Worker CLI, evitando implementazioni duplicate.
- Mantenere le interfacce utente indipendenti dalla persistenza e dalle integrazioni finanziarie.
- Utilizzare adapter e interfacce dove esiste una concreta necessità di disaccoppiamento.
- Privilegiare le funzionalità standard di .NET rispetto a dipendenze esterne non necessarie.
- Evitare microservizi, CQRS, event sourcing, message broker dedicati e altre complessità non giustificate dai requisiti.
- Preservare la possibilità di evoluzione dell'architettura senza anticipare esigenze future non ancora definite.

Le decisioni architetturali significative devono essere documentate in `DECISIONS.md` e, quando opportuno, attraverso specifici ADR.

## 4. Coding Standards e Best Practices

Seguire le prassi consolidate dell'ingegneria del software e le convenzioni idiomatiche dello sviluppo C#/.NET, privilegiando leggibilità, manutenibilità, correttezza e semplicità.

### Principi di sviluppo

- **SOLID:** applicare pragmaticamente i principi SOLID, garantendo responsabilità chiare, astrazioni appropriate e basso accoppiamento.
- **DRY (Don't Repeat Yourself):** evitare duplicazioni non necessarie della logica di business, delle regole di validazione e delle configurazioni.
- **KISS (Keep It Simple, Stupid):** preferire soluzioni semplici, dirette e facilmente comprensibili.
- **YAGNI (You Aren't Gonna Need It):** non implementare funzionalità o astrazioni non richieste dalle specifiche correnti.
- **Separation of Concerns:** mantenere una chiara separazione delle responsabilità tra componenti e livelli applicativi.
- **Single Source of Truth:** evitare rappresentazioni ridondanti e potenzialmente incoerenti delle informazioni e delle regole di business.

Applicare questi principi in maniera proporzionata alle dimensioni e agli obiettivi del PoC. Non introdurre complessità esclusivamente per soddisfare formalmente un principio o un design pattern.

### Leggibilità e nomenclatura

- Utilizzare nomi significativi, espliciti e coerenti.
- Rispettare le convenzioni standard di nomenclatura C#.
- Preferire codice leggibile e autoesplicativo rispetto a implementazioni eccessivamente concise o sofisticate.
- Mantenere classi e metodi focalizzati sulle rispettive responsabilità.
- Evitare valori magici, duplicazioni di costanti e dipendenze implicite.
- Rispettare le convenzioni definite nel file `.editorconfig`.
- Mantenere coerenza con i pattern già adottati nel progetto.

### Commenti e documentazione del codice

- Utilizzare commenti significativi per spiegare regole di business non evidenti, motivazioni progettuali, vincoli, assunzioni e casi particolari.
- Privilegiare commenti che spiegano il motivo di una scelta implementativa, non semplicemente ciò che il codice esegue.
- Evitare commenti ridondanti, obsoleti o puramente descrittivi.
- Documentare adeguatamente le operazioni finanziarie e i relativi meccanismi di protezione.
- Utilizzare commenti XML per interfacce pubbliche, contratti, classi e metodi significativi, quando apportano informazioni utili.
- Aggiornare i commenti contestualmente alle modifiche del codice.

### Gestione degli errori

- Gestire esplicitamente gli errori e le condizioni anomale.
- Non ignorare eccezioni o esiti inattesi.
- Evitare blocchi `catch` vuoti.
- Distinguere gli errori di validazione, gli errori di business e gli errori infrastrutturali.
- Restituire messaggi di errore appropriati al contesto e al destinatario.
- Non esporre dettagli implementativi o informazioni sensibili nelle risposte API.

### Logging

- Utilizzare logging strutturato.
- Adottare livelli di severità appropriati.
- Includere identificativi di correlazione quando utili alla tracciabilità delle operazioni.
- Non registrare credenziali, segreti o dati personali e finanziari sensibili.
- Rendere identificabili gli errori e le transizioni significative del processo di pagamento.

### Debito tecnico

- Documentare le semplificazioni intenzionali, le limitazioni note e le soluzioni temporanee.
- Non presentare una soluzione dimostrativa come pronta per la produzione.
- Evitare ottimizzazioni premature.
- Non effettuare refactoring non pertinenti all'attività autorizzata.
- Segnalare le opportunità di miglioramento senza implementarle automaticamente.

## 5. Manutenibilità e responsabilità umana

Tutto il codice generato deve essere comprensibile, revisionabile e manutenibile da uno sviluppatore umano.

- Non introdurre livelli di astrazione non necessari.
- Evitare l'utilizzo ingiustificato di reflection, metaprogrammazione, costrutti generici complessi o meccanismi impliciti.
- Preferire librerie standard e pattern consolidati quando soddisfano adeguatamente i requisiti.
- Non introdurre dipendenze esterne esclusivamente per ridurre lo sforzo implementativo dell'agente.
- Non modificare decisioni architetturali senza approvazione esplicita.
- Motivare le scelte tecniche significative, illustrandone alternative, vantaggi, svantaggi e conseguenze.

L'agente supporta lo sviluppo del progetto, ma non sostituisce la responsabilità decisionale del suo responsabile tecnico.

## 6. Convenzioni linguistiche e denominazioni

Utilizzare le seguenti convenzioni:

- Nome del repository: `demo-pagamenti-condomini`.
- Titolo italiano: Gestione dei pagamenti condominiali.
- Titolo inglese: Condo Payment Manager.
- Namespace principale: `CondoPaymentManager`.
- Nome base della Solution: `CondoPaymentManager`.
- Terminologia inglese per le entità: `Condo` e `Condos`.
- Codice sorgente, identificatori e commenti: inglese.
- Documentazione funzionale, tecnica e operativa: italiano.
- Testi dell'interfaccia utente: italiano.
- Messaggi di commit: inglese.

Utilizzare la terminologia Payment Management e Payment Processing per descrivere le funzionalità del sistema.

Non introdurre riferimenti, nomi, loghi o marchi di aziende terze che possano suggerire affiliazioni commerciali inesistenti.

## 7. Correttezza dei processi finanziari

La correttezza del processo finanziario è prioritaria rispetto alla quantità delle funzionalità implementate.

### Importi monetari e date

- Utilizzare il tipo `decimal` in C#.
- Utilizzare `decimal(18,2)` in SQL Server per gli importi monetari del PoC.
- Non utilizzare tipi floating point (`float` o `double`) per rappresentare importi monetari.
- Utilizzare EUR come valuta di riferimento.
- Utilizzare UTC per i timestamp degli eventi e delle operazioni.
- Distinguere le date di scadenza dalle date e dagli orari di esecuzione.

### Regole di business

- Distinguere chiaramente fattura, approvazione e disposizione di pagamento.
- Validare le regole di business lato backend.
- Non consentire modifiche arbitrarie agli stati finanziari attraverso operazioni CRUD generiche.
- Utilizzare comandi applicativi espliciti per le operazioni finanziarie.
- Consentire esclusivamente le transizioni di stato previste dal modello.
- Non cancellare lo storico delle operazioni finanziarie.

### Consistenza, concorrenza e idempotenza

- Utilizzare transazioni SQL per le operazioni che richiedono atomicità.
- Garantire l'integrità dei dati attraverso primary key, foreign key, unique constraint e altri vincoli appropriati.
- Gestire esplicitamente la concorrenza tra richieste applicative e processi di elaborazione.
- Rendere idempotenti le operazioni di approvazione ed esecuzione dei pagamenti.
- Prevenire la generazione di disposizioni duplicate.
- Prevenire l'esecuzione di transazioni finanziarie duplicate, anche in presenza di elaborazioni concorrenti o ripetute.
- Non considerare automaticamente un timeout come un pagamento fallito.
- Non ripetere una disposizione con esito ignoto senza averne verificato lo stato presso il provider.
- Preservare lo storico delle transizioni e degli eventi significativi.

### Provider finanziario simulato

- Utilizzare esclusivamente un provider finanziario simulato.
- Rendere persistente e deterministico il comportamento del provider.
- Mantenere distinto lo stato conosciuto dalla piattaforma dallo stato effettivo della transazione simulata.
- Utilizzare `MockTransactions` per rappresentare le operazioni registrate dal provider simulato.
- Consentire la simulazione di successo, rifiuto, timeout ed esito incerto.
- Consentire la riconciliazione degli esiti senza generare movimenti finanziari duplicati.

## 8. Sicurezza e protezione dei dati

Adottare misure di sicurezza proporzionate al contesto dimostrativo, senza introdurre una falsa percezione di adeguatezza produttiva.

- Utilizzare esclusivamente dati sintetici.
- Non utilizzare dati personali o finanziari reali.
- Non effettuare chiamate a servizi bancari o finanziari reali.
- Non inserire credenziali reali, token o segreti nel codice sorgente, nella documentazione o nel repository.
- Utilizzare configurazioni esterne per i parametri dipendenti dall'ambiente.
- Non esporre informazioni sensibili nei log.
- Validare gli input ricevuti dai client.
- Utilizzare query parametrizzate o le funzionalità appropriate di Entity Framework Core.
- Non delegare al frontend la validazione delle regole finanziarie.
- Preservare la tracciabilità delle operazioni.
- Documentare le limitazioni di sicurezza del PoC e distinguere i controlli implementati da quelli necessari in un ambiente produttivo.

Non dichiarare conformità normativa, certificazioni o garanzie di sicurezza che non siano state effettivamente verificate.

## 9. Testing e qualità

Progettare il codice affinché la logica di business sia verificabile indipendentemente dall'interfaccia utente.

- Utilizzare xUnit per i test automatici.
- Prevedere unit test per la logica applicativa e le regole di business.
- Prevedere integration test per le interazioni significative con SQL Server e gli altri componenti.
- Utilizzare dati di test sintetici, riproducibili e deterministici.
- Verificare sia i percorsi nominali sia le condizioni anomale.
- Aggiungere test di regressione quando viene corretto un difetto significativo.
- Non modificare o disabilitare test al solo scopo di ottenere una build positiva.
- Non dichiarare test eseguiti o superati se non sono stati realmente eseguiti.

I test del processo finanziario devono coprire almeno:

- Approvazione valida.
- Approvazione ripetuta.
- Approvazioni concorrenti.
- Pagamento eseguito correttamente.
- Pagamento rifiutato.
- Pagamento non ancora autorizzato.
- Pagamento con scadenza futura.
- Timeout con esito incerto.
- Riconciliazione di un esito incerto.
- Riesecuzione del Worker CLI.
- Elaborazione concorrente dello stesso pagamento.
- Prevenzione delle transazioni duplicate.
- Generazione e persistenza delle notifiche.

La copertura dei percorsi critici è più importante del raggiungimento di una percentuale arbitraria di code coverage.

## 10. Workflow di sviluppo

Lavorare su una sola milestone o attività esplicitamente autorizzata alla volta.

### Prima dell'implementazione

1. Leggere la documentazione pertinente.
2. Verificare lo stato corrente del repository.
3. Identificare i requisiti e i criteri di accettazione applicabili.
4. Presentare un piano implementativo sintetico.
5. Segnalare eventuali incongruenze, rischi o decisioni ancora aperte.
6. Attendere l'approvazione prima di modificare i file.

### Durante l'implementazione

- Rispettare il perimetro dell'attività autorizzata.
- Procedere attraverso modifiche circoscritte e coerenti.
- Non introdurre funzionalità non richieste.
- Non modificare autonomamente requisiti o criteri di accettazione.
- Non sovrascrivere modifiche dell'utente non pertinenti all'attività.
- Non eseguire operazioni distruttive o irreversibili senza autorizzazione.
- Mantenere coerenti codice, configurazioni, migrazioni e documentazione.
- Quando si introduce o modifica una REST API, aggiornare nella stessa modifica la collection YAML v3 in `tests/postman/`, le asserzioni e le istruzioni interessate. Conservare segreti e token solo nella configurazione locale.
- Segnalare eventuali impedimenti tecnici e proporre alternative motivate.

### Al termine dell'implementazione

- Eseguire build e test applicabili all'attività. Per modifiche esclusivamente documentali, verificare la documentazione interessata.
- Verificare il rispetto dei criteri di accettazione.
- Revisionare le modifiche apportate.
- Aggiornare la documentazione interessata.
- Aggiornare `HANDOFF.md` per le attività che prevedono modifiche.
- Dopo la verifica dei criteri e l’approvazione esplicita della chiusura, segnare la milestone come completata in `ROADMAP.md` e registrare gli esiti in `HANDOFF.md`. Includere entrambi gli aggiornamenti nel commit finale del branch che chiude la milestone, così che le ultime modifiche e la chiusura confluiscano in `main` tramite la stessa Pull Request.
- Segnalare eventuali limitazioni, rischi o attività residue.
- Attendere la revisione e l'approvazione umana.

## 11. Versionamento e pubblicazione

Da M2 adottare GitHub Flow semplificato.

- Mantenere `main` stabile e svolgere lo sviluppo sui branch di lavoro.
- Creare il branch di lavoro da `main` aggiornato da `origin/main`, con un nome descrittivo preceduto da `feature/`, `fix/`, `docs/` o `chore/`.
- Una milestone può essere suddivisa in più feature branch e Pull Request. Privilegiare modifiche circoscritte, coerenti e facilmente revisionabili.
- Eseguire sviluppo, verifiche e commit sul branch di lavoro.
- Integrare in `main` tramite Pull Request dopo il superamento delle verifiche e con autorizzazione esplicita al merge.
- Dopo il merge, verificare che la Pull Request sia integrata e che il branch non contenga lavoro da conservare prima di eliminarlo.
- Ogni aggiornamento di `main` avvia il workflow di pubblicazione automatica della documentazione su GitHub Pages.

- Mantenere le modifiche piccole, coerenti e facilmente revisionabili.
- Utilizzare messaggi di commit secondo la convenzione Conventional Commits.
- Non includere artefatti di compilazione, ambienti virtuali, file temporanei o configurazioni locali nel repository.
- Rispettare le esclusioni definite in `.gitignore`.
- Non versionare credenziali o segreti.
- Non modificare o riscrivere la cronologia Git senza autorizzazione.
- Non eseguire commit, push, merge, release o pubblicazioni senza richiesta esplicita.
- Non modificare autonomamente la visibilità del repository.

## 12. Documentazione

Applicare il principio Documentation as Code.

La documentazione deve rimanere coerente con i requisiti, le decisioni architetturali e lo stato effettivo dell'implementazione.

Distinguere chiaramente:

- La documentazione pubblica del progetto, contenuta in `docs/`.
- La documentazione operativa e le direttive di sviluppo.
- Le istruzioni di installazione ed esecuzione, contenute principalmente nel `README.md`.
- Le note interne relative alla preparazione della demo e alla pubblicazione.

Non inserire nella documentazione pubblica dettagli operativi relativi agli agenti AI, alla preparazione del colloquio o all'organizzazione interna dello sviluppo, salvo quanto già previsto nella presentazione generale del progetto.

Non descrivere funzionalità pianificate come se fossero già implementate.

Non modificare autonomamente le decisioni progettuali consolidate per adeguare la documentazione a un'implementazione divergente.

## 13. Passaggio di consegne

Le revisioni in sola lettura lasciano invariati `HANDOFF.md` e gli altri file e riportano le verifiche nel report. Al termine di un'attività che prevede modifiche, aggiornare `HANDOFF.md` riportando:

- Milestone e attività corrente.
- Obiettivi raggiunti.
- File creati o modificati.
- Decisioni implementative significative.
- Comandi eseguiti.
- Risultati effettivi di build e test.
- Problemi riscontrati.
- Limitazioni note e rischi residui.
- Attività suggerite per il passo successivo.
- Eventuali decisioni che richiedono approvazione.

Non modificare autonomamente la roadmap o dichiarare completata una milestone senza averne verificato i criteri di accettazione e ottenuto l'approvazione.

## 14. Definition of Done

Un'attività può essere considerata completata quando:

- I requisiti applicabili sono soddisfatti.
- I criteri di accettazione sono stati verificati.
- Il codice rispetta le convenzioni del progetto.
- Le modifiche sono coerenti con l'architettura concordata.
- Le build e i test applicabili alla natura dell'attività sono stati eseguiti con successo.
- La documentazione interessata è stata aggiornata.
- Le limitazioni e il debito tecnico sono esplicitamente documentati.
- Il diff è comprensibile e pronto per la revisione umana.
- `HANDOFF.md` è aggiornato se l'attività prevedeva modifiche.

Qualora un controllo non possa essere eseguito, dichiararlo esplicitamente, indicandone la motivazione.

Non inventare risultati, verifiche, misurazioni o esecuzioni di test.

## 15. Principio guida finale

Privilegiare sempre una soluzione semplice, corretta, comprensibile, verificabile e coerente con gli obiettivi del progetto.

La qualità del software deve supportare gli obiettivi del PoC, senza diventare una giustificazione per introdurre complessità non necessarie.

In caso di conflitto tra requisiti, documentazione e implementazione, segnalare l'incongruenza e richiedere una decisione prima di procedere.
