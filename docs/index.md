---
hide:
  - toc
---
# Gestione dei pagamenti condominiali

**PoC di architettura, documentazione e codice per una piattaforma di gestione pagamenti e notifiche.**

Il progetto parte da uno scenario di gestione dei pagamenti condominiali e ne sviluppa l’analisi funzionale, l’architettura e un’implementazione dimostrativa.

L'iniziativa non ha la pretesa di costituire una proposta di implementazione per un prodotto reale, né di rappresentare una soluzione migliore o peggiore rispetto a piattaforme già esistenti, delle quali non conosco l'architettura, i vincoli o lo stato di sviluppo. Le ipotesi sono formulate esclusivamente per delimitare un esercizio indipendente.

Il mio obiettivo è dimostrare interesse per il dominio applicativo, voglia di fare e capacità di tradurre un problema di business in scelte tecniche motivate, verificabili e proporzionate al contesto. Il valore della dimostrazione non sta nella completezza del prodotto, ma nella coerenza tra analisi, architettura e implementazione, nella cura dei processi finanziari e nella consapevolezza dei compromessi adottati.

## Perimetro e limitazioni

Il proof of concept (PoC) è pensato per un ambiente locale, con un account dimostrativo autenticato tramite ASP.NET Core Identity e dati esclusivamente sintetici. Le transazioni sono simulate: non sono previsti movimenti di denaro reali, collegamenti a banche, credenziali finanziarie, autenticazione produttiva o trattamento di dati personali reali. La vista mobile è un layout responsive del portale, non un'app distribuita sugli store. Sono esclusi credito, fatturazione elettronica, F24, carte, recupero crediti, pagamenti parziali e contabilità completa. Non si presume che la piattaforma detenga fondi o conceda credito.

Il portale responsive, l’API REST e il Worker CLI sono disponibili in locale. Puoi registrare una fattura da desktop, approvarla da mobile e osservare l’aggiornamento della disposizione e dello storico in entrambe le sessioni. La pagina **Notifiche** conserva gli avvisi di approvazione e di esito, consultabili anche dopo una disconnessione. [Architettura](architecture.md) · [Ciclo di vita della disposizione](payment-workflow.md#payment-processing-ciclo-di-vita-della-disposizione)

## Il portale in uso

La vista desktop mostra la disposizione sintetica e lo storico della riconciliazione, da **Esito incerto** a **Eseguito**.

![Dettaglio desktop della disposizione con stato Eseguito e riconciliazione nello storico](assets/screenshots/disposizione-desktop.png)

La vista mobile mostra lo storico delle notifiche e lo stato di lettura condiviso tra le sessioni.

![Elenco mobile delle notifiche con l’esito riconciliato e le altre notifiche da leggere](assets/screenshots/notifiche-mobile.png)
