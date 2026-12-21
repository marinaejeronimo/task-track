# TaskTrack web

The Angular page of TaskTrack. To set up the whole project, see the [main README](../../README.md).

With both APIs running, run these commands in this folder:

| Command | What it does |
|---|---|
| `npm ci` | Installs the packages |
| `npm start` | Starts the page at <http://localhost:4200> and forwards `/api` to the two APIs |
| `npm test -- --watch=false` | Runs the tests once |
| `npm run build` | Creates the production build in `dist/` |

## Folders in `src/app`

| Folder | What it contains |
|---|---|
| `core` | Session, login guard, token interceptor and API error messages |
| `features/auth` | Login and registration |
| `features/tasks` | Task list, card and form |
| `shared` | Components and validators used by more than one page |
| `testing` | Helper that drives the pages in the tests |
