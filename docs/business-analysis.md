# Analisi funzionale

## Scenario di riferimento

Un amministratore gestisce più condomini. Ciascun condominio sostiene spese ricorrenti e occasionali per servizi quali pulizie, manutenzione degli ascensori, utenze e interventi sugli impianti. I fornitori emettono fatture che identificano il condominio debitore, l'importo e la scadenza. Un singolo fornitore può lavorare per più condomini.

L'amministratore deve sapere quali fatture sono ancora da verificare, quali sono state autorizzate, quali devono essere pagate e quali hanno effettivamente ottenuto un esito positivo. La sola registrazione di una fattura non autorizza un movimento di denaro; allo stesso modo, l'invio di una disposizione non dimostra che il pagamento sia stato eseguito. La distinzione è fondamentale per evitare errori, ritardi e duplicazioni.

Immaginiamo quindi uno strumento che raccolga queste informazioni e permetta all'amministratore di seguire il processo dalla registrazione della fattura fino alla comunicazione dell'esito. Non intendiamo sostituire un gestionale condominiale completo: ci concentriamo su una porzione ben delimitata del problema.

## Attori e responsabilità

|Attore|Ruolo nello scenario|
|-|-|
|Approvatore fatture|Riceve gli avvisi di validazione positiva, valuta le fatture validate in attesa e può approvarle per tutti i condomini dello studio.|
|Amministratore|Consulta le anagrafiche, registra le fatture, verifica i dati e autorizza i pagamenti; controlla gli esiti e le anomalie.|
|Condominio|Soggetto a cui è attribuita la spesa; ha più fatture e fornitori.|
|Fornitore|Emette la fattura ed è il beneficiario del pagamento. Non dispone di accesso al sistema.|
|Servizio di pagamento|Riceve la disposizione autorizzata, ne elabora l'esito e consente di verificarlo successivamente. Nel PoC è simulato.|
|Processo automatico|Individua i pagamenti autorizzati e giunti a scadenza, avvia l'esecuzione, registra gli esiti e gestisce le verifiche necessarie.|

## Lo strumento ipotizzato

La soluzione consiste in un portale utilizzabile da desktop e da mobile, un servizio applicativo centrale e un processo automatico per le operazioni differite. Entrambe le viste lavorano sugli stessi dati: il portale desktop privilegia le liste e la registrazione delle fatture; la vista mobile privilegia la consultazione rapida, l'approvazione e le notifiche. Le regole decisionali rimangono centralizzate lato server.

Il PoC utilizza due condomini e alcuni fornitori già registrati. Nel PoC le anagrafiche sono in sola lettura.

### Dalla fattura all'autorizzazione

L'amministratore seleziona un condominio e un fornitore, registra il numero della fattura, l'importo e la scadenza. La fattura è consultabile da entrambe le viste, ma non è ancora una disposizione di pagamento. La verifica e l'approvazione sono azioni consapevoli dell'amministratore: con l'approvazione il sistema crea una disposizione autorizzata e pianifica l'attività di esecuzione. Una fattura non approvata non può essere pagata dal processo automatico.

Nel modello semplificato, ciascuna fattura può generare al massimo una disposizione, per l'intero importo in euro. Non sono previste rate, pagamenti parziali o una gestione completa della liquidità. Non si presume alcun ruolo bancario della piattaforma.

### Esecuzione e comunicazione dell'esito

Alla data prevista il processo automatico seleziona le disposizioni autorizzate e dovute. Il PoC avvia manualmente tale processo da terminale, simulando l'intervento di uno scheduler. Il servizio di pagamento simulato restituisce un riferimento e un esito oppure simula un problema di comunicazione. L'applicazione aggiorna lo stato e conserva gli eventi che consentono di ricostruire quanto accaduto.

L'amministratore non deve rimanere davanti alla schermata durante l'esecuzione: l'esito viene registrato e reso consultabile da entrambe le viste. Se sono aperte, ricevono un aggiornamento in tempo reale; se erano disconnesse, recuperano lo stato persistito al successivo accesso.

### Eccezioni e verifiche

Un rifiuto definitivo è distinto da un'interruzione di comunicazione. Nel secondo caso il servizio esterno potrebbe aver già accettato il pagamento: un nuovo invio alla cieca sarebbe rischioso. La disposizione resta con esito incerto finché una verifica non permette di stabilirne l'esito. Anche una seconda approvazione o una nuova esecuzione del batch non deve creare un pagamento duplicato.

## Esempio end-to-end

L’amministratore registra dal desktop una fattura già scaduta di 450,25 euro per la manutenzione del Condominio Manzoni. Allega il PDF firmato. Solo dopo la verifica positiva l’Approvatore fatture riceve l’avviso in tempo reale. Apre il dettaglio sul mobile, scarica il PDF e verifica i dati prima di approvare.

![Fattura validata nell’area dell’approvatore prima della conferma](assets/screenshots/fattura-mobile.png)

L’amministratore riceve la conferma sul desktop e può consultare la disposizione. Il Worker esegue il pagamento simulato. Una seconda elaborazione non deve generare un altro movimento. In caso di timeout dopo l’accettazione, l’esito resta incerto fino alla riconciliazione.

![Avviso di autorizzazione e collegamento alla disposizione sul desktop amministrativo](assets/screenshots/disposizione-desktop.png)

Se l’amministratore registra un’altra fattura con PDF senza firma, vede **Firma digitale mancante**. La fattura non appare nell’elenco dell’approvatore, non genera avvisi né disposizioni e resta bloccata anche per l’amministratore.

Il [workflow](payment-workflow.md) formalizza questi passaggi; i [requisiti](requirements.md) li traducono in comportamenti verificabili.
