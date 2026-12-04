# Note operative — pubblicazione

La documentazione è generata da Zensical a partire da `docs/`. La pipeline GitHub Actions compila il sito su push e pull request; il deploy è esclusivamente manuale da main. Solo la cartella `site/` viene pubblicata, non i file operativi alla radice (che saranno comunque leggibili se il repository diventa pubblico).

1. Verificare build locale e contenuti. Prima di rendere pubblico il repository, rivedere anche `notes/`, `prompts/` e i documenti operativi versionati, che diventerebbero accessibili con il resto del repository. Mantenere il repository privato fino alla revisione.
2. Quando autorizzato, scegliere visibilità e licenza. GitHub Pages per repository privati dipende dal piano GitHub; la visibilità del sito è distinta da quella del repository.
3. In Settings → Pages scegliere GitHub Actions come Source.
4. In Actions → Documentation → Run workflow, scegliere main e abilitare `publish`.
5. Verificare l'URL restituito dal job di deploy. Non pubblicare dati reali, segreti o branding di terzi.

Riferimenti: [Zensical](https://zensical.org/docs/), [pubblicazione](https://zensical.org/docs/publish-your-site/), [GitHub Pages](https://docs.github.com/en/pages).
