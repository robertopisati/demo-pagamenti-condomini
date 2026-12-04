# Passaggio di consegne

## Stato al 2026-12-04

M0 completata. Il 2026-12-04 il responsabile tecnico ha approvato il consolidamento documentale e confermato il soddisfacimento dei criteri di accettazione di M1 — Project Foundation, che è completata. Il primo commit dei contenuti progettuali è già presente nella cronologia del repository. Il repository contiene le specifiche e la configurazione documentale. I progetti C#, il database e i test applicativi sono previsti dalle milestone successive.

## Aggiornamenti M1

- `docs/business-analysis.md` e `docs/architecture.md`: stessa identità dimostrativa nelle due viste, anagrafiche in sola lettura, ruoli di Core, API e Worker CLI e diagrammi distinti per esecuzione e dipendenze.
- `docs/payment-workflow.md`, `docs/data-model.md` e `docs/adr/0002-payment-idempotency.md`: recupero atomico del claim scaduto, riconciliazione di `Unknown` senza reinvio e riattivazione dello stesso job per ulteriori verifiche.
- `docs/data-model.md` e `docs/requirements.md`: `PaymentEventId` come riferimento della notifica e rifiuto degli importi non rappresentabili prima della persistenza.
- `docs/adr/0003-relational-database.md`: confronto fra Express, Standard Developer ed Enterprise Developer. SQL Server 2025 Standard Developer resta la scelta per sviluppo e test.
- `AGENTS.md`, `README.md` e `.github/workflows/documentation.yml`: verifiche e handoff commisurati all'attività, Python 3.14.5 per la sola documentazione e bootstrap del virtual environment tramite l'interprete effettivo.
- `.gitignore` e `notes/publishing.md`: esclusioni per configurazioni locali, segreti e backup SQL Server, con revisione delle note, dei prompt e dei documenti operativi prima di un'eventuale apertura del repository.

## Verifiche eseguite

- `.\.venv\Scripts\zensical.exe build --clean --strict` riuscita prima e dopo le modifiche, senza warning. Zensical 0.1.5 dal virtual environment esistente.
- Verificati 17 collegamenti Markdown locali, 11 destinazioni della navigazione, il parsing di TOML, YAML e JSON e la presenza di sei blocchi Mermaid nell'HTML generato.
- Verificati `--version` e `-m venv --help` con l'interprete Python 3.14.5 nel percorso indicato nel README. Riutilizzato il virtual environment esistente.
- `git check-ignore -v` conferma le esclusioni e il mantenimento di `appsettings.Development.json` e `.env.example` tra i possibili file condivisi. `git diff --check` superato. Git ha segnalato la futura conversione LF/CRLF per `.gitignore` e `README.md`.
- La pipeline GitHub Actions e il rendering Mermaid in browser restano da verificare. Build e test applicativi non applicabili a M1. Nessun commit, push o deploy eseguito.

## Presentazione del repository

- Riorganizzato `README.md` per i visitatori. La panoramica punta a `docs/index.md` e lo stato distingue le specifiche disponibili dalle funzionalità previste.
- Rinominata la pagina in `docs/security-and-reliability.md` per evitare il riconoscimento automatico come policy GitHub. Aggiornati `docs/architecture.md` e `zensical.toml`, con la stessa posizione della voce «Sicurezza e affidabilità».
- `.\.venv\Scripts\zensical.exe build --clean --strict` riuscita senza warning. Verificati 18 collegamenti Markdown locali, il riferimento nell'HTML generato, l'identità del contenuto rinominato a parità di terminatori di riga e l'assenza di riferimenti o copie obsolete nelle sorgenti e nel sito generato. `git diff --check` superato. La presentazione sul repository remoto resta da verificare dopo la pubblicazione delle modifiche.

## Prossima milestone

M2 — Data Layer, da avviare su indicazione del responsabile tecnico. La chiusura M1 ha allineato lo stato in `ROADMAP.md`, `README.md` e `DECISIONS.md`.

## Attività rinviate

- **M2** — verificare Docker, Compose e l'edizione effettiva di SQL Server. Sottoporre il piano M2 al responsabile tecnico prima di implementarlo.
- **M4** — definire i dettagli del claim, del recupero delle lease e della ripianificazione, verificando lookup inconcludenti e completamenti tardivi.
- **M6** — un cursore del dispatcher che avanza per ID può saltare un evento se il suo commit diventa visibile in ritardo. Verificare commit concorrenti fuori ordine, riavvio del dispatcher, recupero REST dopo la riconnessione e deduplica degli aggiornamenti.
