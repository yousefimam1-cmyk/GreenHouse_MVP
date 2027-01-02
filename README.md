# Unity room

A separate project that lives on its own branch of this repo. It shares nothing with the Mazraa game.

## Rules

- This repo is PUBLIC. Sample data only: no real stock, sales, prices, customer or staff names, phone numbers or branch details in code, files, pictures, builds or commit messages.
- Work only on `unity-room` or branches that start with `unity-room-`. Never merge into, or from, `mazraa-dev` or any other Mazraa branch.
- The Unity secrets already exist in this repo: `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_LICENSE`. Use them only through `${{ secrets.NAME }}`, never print them.
- Builds: a workflow file on this branch runs on `push`. To start one by hand, give it the same file name as a workflow on the default branch (for example `windows.yml`) and run it with `--ref unity-room`.
- Name releases and artifacts `unity-room-...`. Never use `store-v...`: that name belongs to the Mazraa store updates.
