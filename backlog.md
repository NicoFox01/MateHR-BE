# MateHR-BE — Backlog definitivo (TDD, versión TL)
 
> Documento único. Reemplaza a `backlog.md` y `backlog_detallado.md` como fuente de verdad.
> Escrito como si fuera tu TL: te digo **qué hacer, en qué orden y cómo comprobarlo**. El código lo escribís vos.
> Fecha de la revisión: 2026-12-13. Base: lo que leí en el repo + `AGENTS.md` + `ReadME.md` + los dos backlogs.
 
---
 
# PARTE A — Cómo laburamos (leelo una vez, después ya lo sabés)
 
## A.1 El ciclo de cada ticket
 
Cada ticket arranca igual y se cierra igual:
 
1. **Creá los archivos** que te listo (vacíos, con la clase/archivo y nada más, y si hace falta que compile, la producción con `NotImplementedException`).
2. **Escribí los tests** de la tabla. Todos. Antes de tocar la función.
3. **Corré los tests y confirmá que fallan por la razón correcta** (rojo por lógica, no por error de compilación ni por un mock mal armado). Si falla por compilación, arreglá eso primero.
4. **Escribí la función** siguiendo el paso a paso que te pongo (de a un caso de uso por vez).
5. **Verde.** Después refactor (nombres, duplicación) sin romper nada.
6. **Cerrá el ticket:** corré la suite completa, tildá los criterios de "Listo cuando", un commit con el formato `ID capa: resumen` (ej. `DET-01.4 api: RecruitersController`).
 
Regla de oro: **un ticket = una capa**. No pasás a la capa siguiente hasta tener la anterior en verde.
Orden de capas, siempre: **Domain → Infrastructure → Application → Api**.
 
## A.2 Cómo se arma cada test (los 4 moldes)
 
Cada test de las tablas tiene 3 partes: **qué necesitás** (Arrange), **qué hacés** (Act), **qué tiene que pasar** (Assert). Acá te explico una vez el "cómo" de cada capa; en los tickets sólo te digo los datos.
 
| Capa | Dónde viven los tests | Cómo se arma |
|---|---|---|
| **Domain** | `Tests/Domain/<Modulo>/Entities/*Tests.cs` | Sin mocks, sin base de datos. Construís la entidad con el constructor, llamás al método, mirás las propiedades o que tire la excepción. Un test = un comportamiento. |
| **Infrastructure** | `Tests/Infrastructure/<Modulo>/Repositories/*RepositoryTests.cs` | Usás `InMemoryDbContextFactory` (ya existe en `Tests/Infrastructure/Common`). Sembrás las filas que necesitás directo en el contexto, creás el repositorio con ese contexto, llamás al método y mirás el resultado. **Ojo:** EF InMemory no aplica índices únicos ni FKs, así que la unicidad y las referencias se prueban en Application. |
| **Application** | `Tests/Application/<Modulo>/.../*Tests.cs` | Repositorios y `ITenantContext` con **Moq**. El validador de FluentValidation y el mapper se usan **reales** (`TestMapper` ya existe en `Tests/Application/Common`). Con `Verify` comprobás que el repo se llamó la cantidad correcta de veces y con los argumentos correctos. Cuando algo falla antes de tocar el repo, verificás `Times.Never`. |
| **Api** | `Tests/Api/Controllers/v1/<Modulo>/*ControllerTests.cs` | `CustomWebApplicationFactory` (pipeline real, base en memoria). Sembrás con `SeedTenant`, `SeedUser`, `SeedArea`, etc. y pegás con un `HttpClient` autenticado: `CreateClientAs(rol, tenantId)` cuando no te importa el usuario, o `CreateAuthenticatedClient(user)` cuando necesitás saber el id del usuario. Sin token = `CreateClientWithoutCookies()`. |
 
Reglas generales de test (no se negocian):
 
- Nombre: `Metodo_Escenario_ResultadoEsperado` (como los que ya tenés: `UpdateProfile_WithDifferentEmail_UpdatesEmailAndChangesSecurityStamp`).
- Cada test crea sus propios datos. Nada de estado compartido entre tests.
- Todo lo que usan los tests tiene que ser `public` (no hay `InternalsVisibleTo`), validadores incluidos.
- Fechas: **nunca** compares `DateTimeOffset.UtcNow` exacto; usá `BeCloseTo(ahora, 2 segundos)` o pasá el momento como parámetro.
- Si un test pasa "de casualidad" (por ejemplo porque el dato de prueba coincide con el valor original), no sirve. Elegí datos **distintos** a los de partida. (Ver hallazgo H-03: ya te pasó.)
- Los tests de aislamiento entre tenants son obligatorios en Infrastructure y Application.
- No modificás un test para que pase. Si el test está mal, lo discutimos.
 
## A.3 Cómo está armado cada caso de uso (el patrón que ya usás)
 
- Una clase por caso de uso, con **una** interfaz, registrada como `Scoped` en el `DependencyInjection.cs` del módulo. Método `ExecuteAsync`. Sin MediatR.
- Carpetas por recurso: `Commands/ Queries/ DTOs/ Interfaces/ Mappings/ Validators/`.
- Orden de pasos de un command: **validar DTO** (`ValidateAsync(dto, ct)`) → **tenant** (`ITenantContext.CurrentTenantId`, si es `null` → `UnauthorizedAccessException`) → **reglas** → **repositorio** → **mapear a response**.
- Los repositorios devuelven la entidad o lanzan `KeyNotFoundException` (→ 404). Siempre reciben `tenantId` explícito y filtran por él.
- Si Application necesita "algo de EF", no: se agrega un método a la interfaz del repositorio en Domain y se implementa en Infrastructure.
 
## A.4 Mapa de errores (qué excepción da qué HTTP)
 
| Excepción | HTTP |
|---|---|
| `ValidationException` (FluentValidation) | 400 con errores por campo |
| `ArgumentException` / `ArgumentOutOfRangeException` (guardas de dominio) | 400 |
| `UnauthorizedAccessException` (sin tenant / acción prohibida) | 403 |
| `KeyNotFoundException` | 404 |
| `DuplicateEntityNameException`, `EmailAlreadyExistsException`, `EntityInUseException`, `JobAlreadyClosedException`, `SlugAlreadyExistsException` | 409 |
| `InvalidCredentialsException` | 401 |
| **`InvalidOperationException` genérica** | **500 (hoy no está mapeada, ver D-04)** |
 
> Regla: ningún caso de negocio puede terminar en 500. Si necesitás un 409 nuevo, creás una excepción **específica** y la mapeás en `ExceptionMiddleware`. No mapees `InvalidOperationException` entera a 409.
 
## A.5 Comandos (Windows, `dotnet` en el PATH)
 
```bash
dotnet build Tests/MateHR.Tests.csproj
dotnet test Tests/MateHR.Tests.csproj --filter "FullyQualifiedName~NombreDeLaClaseOModulo" --logger "console;verbosity=detailed"
dotnet test Tests/MateHR.Tests.csproj            # suite completa antes de cerrar un ticket
```
 
Si el IDE te muestra resultados viejos: `dotnet clean` + rebuild.
 
## A.6 Dónde van los archivos (lo digo completo en los primeros tickets, después ya lo sabés)
 
```text
MateHR.Domain/<Modulo>/{Entities, Enums, Interfaces, Exceptions, Common}
MateHR.Application/<Modulo>/<Recurso>/{Commands, Queries, DTOs, Interfaces, Mappings, Validators}
MateHR.Application/<Modulo>/DependencyInjection.cs
MateHR.Infrastructure/Persistance/{Configurations, Repositories, Migrations}     <- sí, "Persistance" con esa grafía; no la toques
MateHR.Api/Controllers/v1/<Modulo>/<Recurso>Controller.cs
Tests/{Domain, Infrastructure, Application, Api}/...
```
 
---
 
# PARTE B — Qué tenemos y qué le falta (análisis del TL)
 
## B.1 Estado real del repo (2026-12-13)
 
> Lo verifiqué **mirando los archivos**, no corriendo la suite. "Existe" no es "está verde": antes de arrancar cualquier ticket corré `dotnet test` completo y confirmá.
 
| Tema | Estado | Evidencia |
|---|---|---|
| Auth / Tenants / Users (base) | ✅ hecho | Controllers, use cases y tests presentes. |
| REC-00 fundamentos (enums, guard, excepciones, policies, DI) | ✅ hecho (REC-00.2 va incremental) | `MateHR.Domain/Recruitment/{Common,Enums,Exceptions}`, `AuthPolicies` con `RequireTenantAdmin` y `RequireRecruiter`. |
| REC-01 `JobStatus` (4 capas) | ✅ hecho | Dominio, repo, use cases, `JobStatusesController` y sus tests. |
| REC-02 `Area` (4 capas) | ✅ hecho (los docs dicen que no) | `AreaRepository`, `Areas/**` en Application, `AreasController` (con ruta `…/areas`, el bug de ruta ya está corregido) y `AreasControllerTests`. |
| DET-01.1 `User.UpdateProfile` | ✅ hecho (el backlog dice "Pendiente") | Método y tests en `UserTests`. **Pero con un defecto, ver H-03.** |
| DET-01.2 repo de usuarios | ✅ hecho | `ExistsByEmailAsync(email, excludeUserId)` y `GetByTenantAndRolePagedAsync`. |
| DET-01.3 use cases de Recruiters | ✅ hecho | `Users/Commands/Recruiter/*`, `Users/Queries/Recruiter/*`, validadores, DI, tests en `Tests/Application/Users/Recruiters`. |
| **DET-01.4 `RecruitersController`** | ❌ **falta — es donde estás parado** | No existe en `MateHR.Api/Controllers/v1/Recruitment/` (sólo `AreasController` y `JobStatusesController`). |
| DET-01.5 SuperAdmin gestiona Admins/Recruiters | ❌ falta | `UsersController` sólo tiene `GET`, `POST` y `PATCH {id}/status`. |
| DET-01.6 operativa "olvidé mi contraseña" | ❌ falta (es documentación) | — |
| Creación de empleados por tenant | ❌ **requerimiento pendiente que quedó a medias** | `UserRole.Employee` existe pero no hay use cases ni endpoints. |
| REC-03 a REC-07 (SubArea, Client, ProcessStep, SearchReason, CandidateProcessStatus) | ❌ falta | Sólo existe el molde de catálogo (`ICatalogEntity`, `ICatalogRepository<T>`, `CatalogRepository<T>`). |
| REC-08 a REC-11 (Job, Candidate, SelectionProcess, portal) | ❌ falta | — |
| Migraciones de Recruitment | 🟡 parcial | `AddJobStatusEntity`, `AreaEntity`, `AddJobStatusIsActive`. |
 
## B.2 Hallazgos (lo que encontré revisando todo)
 
Severidad: 🔴 rompe algo / seguridad · 🟠 hueco de diseño que te va a doler · 🟡 mejora · ⚪ prolijidad.
 
| # | Sev. | Hallazgo | Qué hacemos |
|---|---|---|---|
| H-01 | 🟠 | **Docs desfasados.** `AGENTS.md §11` dice que REC-02.3/02.4 están pendientes y el backlog dice DET-01.1 pendiente; ya están hechos. Los backlogs también marcan rutas de tests (`Tests/Api/Recruitment/…`) que no son las reales (`Tests/Api/Controllers/v1/Recruitment/…`). | Ticket **DOC-01**. |
| H-02 | 🟠 | **`InvalidOperationException` sin mapear (D-04).** `ConfirmJobDeletion` sin solicitud, `Activate/Deactivate` de dominio doble, etc., terminarían en 500. | Excepciones específicas en **REC-00.6**. |
| H-03 | 🔴 | **`User.UpdateProfile` no es atómico y los tests pasan de casualidad.** Asigna `FirstName` y `LastName` **antes** de validar el email: si mandás `("María", "Gómez", "mail-invalido")` el nombre queda cambiado aunque tire excepción. Los tests "…PreservesState" no lo detectan porque el nombre que mandan (`"Ana"`, `"Pérez"`) es **igual** al de `CreateUser()` por defecto. | Ticket **DET-01.0** (arreglar el test primero, verlo en rojo, arreglar la función). |
| H-04 | 🔴 | **El login no mira el estado del tenant.** `LoginUser` sólo chequea `user.CanAuthenticate()` (usuario activo). Un tenant `Suspended` o `Inactive` (impago, baja) sigue entrando. La idea de "bloqueo por impago" del SuperAdmin queda sin efecto. | Ticket **SEC-01**. |
| H-05 | 🟠 | **El `Job` del backlog no apunta al `Client`.** REC-04 crea clientes "para asociarlos a los jobs", pero `Job` tiene `ClientType` + `ClientName` en texto libre. Los datos del cliente se duplican y nunca se cruzan. | `Job.ClientId` (D-13). |
| H-06 | 🟠 | **`Job.IsActive` mezcla tres cosas:** cerrado, borrado y "no publicado". Con `Close` y `ConfirmDeletion` ambos en `IsActive=false` no podés distinguir un job cerrado de uno borrado (ni reabrirlo). | D-14: `IsActive` = no borrado; "cerrado" = `CloseDate != null`. |
| H-07 | 🟠 | **No hay cómo cancelar un pedido de borrado.** El recruiter pide, el admin confirma, pero si se equivocó no hay "rechazar/cancelar". | Caso de uso **CancelJobDeletion** en REC-08. |
| H-08 | 🟠 | **El job no tiene descripción pública.** `Observations` es interno. El portal externo (REC-11) no tiene qué mostrar. | Campo `Description` en `Job` (D-15). |
| H-09 | 🔴 | **Borrar un `Area` con `SubArea`s rompe.** `IsInUseAsync` devuelve `false` hasta que exista Job (D-01), pero además `SubArea` referencia `Area` con `Restrict`: el delete pasaría el chequeo de Application y explotaría en la base con 500. | `AreaRepository.IsInUseAsync` considera subáreas en **REC-03.2**; y **todos** los catálogos activan `IsInUse` contra `Job` en **REC-08.2**. |
| H-10 | 🟠 | **El nombre de una subárea es único por área, no por tenant.** El molde `CatalogRepository.NameExistsAsync` es por tenant: "Backend" en Tecnología chocaría con "Backend" en Datos. | `NameExistsInAreaAsync` propio en **REC-03.2**. |
| H-11 | 🟠 | **Dependencia circular REC-09 ↔ REC-10.** REC-09 "depende de REC-10 para el historial" y REC-10 depende de REC-09. | Se corta: REC-09 va sin historial y el historial se engancha en **REC-10.5**. |
| H-12 | 🟠 | **Un tenant nuevo no tiene catálogos.** D-02 necesita un estado inicial de proceso por tenant; un tenant recién creado no tiene ninguno y el apply del portal fallaría. | **REC-12** (catálogos por defecto) + excepción clara si falta el inicial. |
| H-13 | 🔴 | **El apply público ignora `Tenant.RecruitmentMode`.** El tenant tiene modo `Internal / External / Hybrid`. Un tenant `Internal` no debería recibir postulaciones externas. Tampoco se mira `Tenant.Status`. | Regla en **REC-11.3**. |
| H-14 | 🟠 | **El portal "`GET /public/jobs`" mezclaría los jobs de todos los tenants.** El backlog resuelve el tenant buscando el job por id global (D-11), pero el listado no tiene id. | Ruta por slug: `/api/v1/public/{tenantSlug}/jobs` (D-11 revisada). |
| H-15 | 🟠 | **Datos personales sin consentimiento.** DNI, teléfono, LinkedIn de candidatos externos. Hace falta registrar que aceptaron la política de privacidad. | `ConsentAcceptedAt` en `Candidate` y `AcceptPrivacyPolicy` obligatorio en el apply (D-17). |
| H-16 | 🟠 | **Contradicciones de datos del apply:** `Candidate` exige `Province` y `Country` válidos, pero `ApplyToJobDto` los declara opcionales. `Location` se declara opcional pero la propiedad es no-nula. | Se hacen obligatorios en el DTO; `Location` pasa a `string?`. |
| H-17 | 🟡 | **`SelectionProcess` duplicado usa `DuplicateEntityNameException`**, cuyo mensaje habla de "nombre". | `SelectionProcessAlreadyExistsException` en **REC-00.6**. |
| H-18 | 🟡 | **Un recruiter puede cambiar su contraseña sin saber la actual** (`PUT /recruiters/{propioId}` con `Password`). Si le roban un token, le cambian la clave. | Backlog **DET-05** (cambiar contraseña pidiendo la actual). |
| H-19 | 🟡 | **La regla "el recruiter sólo edita lo suyo" vive en el controller.** El README dice "sin lógica de negocio en controllers". Es una regla de autorización y está bien como decisión cerrada de DET-01, pero conviene moverla al caso de uso cuando exista `ICurrentUserContext`. | Deuda anotada; `ICurrentUserContext` se crea en **REC-00.5**. |
| H-20 | 🟡 | **D-10 (una sola migración al final) ya no se cumple** (ya hay 3 migraciones de Recruitment) y además es riesgoso. | Nueva regla: **una migración por ticket de Infrastructure que agrega entidades** (`Add<Entidad>`). |
| H-21 | 🟡 | **Decisión de nombre de `Job`.** Único por tenant bloquea reabrir "Backend Developer" cuando el anterior ya cerró, o tener el mismo título para dos clientes. | D-18: único entre jobs **abiertos del mismo cliente**. |
| H-22 | 🟡 | **Un job cerrado o borrado se podría seguir editando.** Nadie lo prohíbe. | Reglas en el dominio de `Job` (REC-08.1). |
| H-23 | 🟡 | **No hay forma de saber en qué paso del pipeline está un candidato.** El job tiene `Steps` (pipeline) y el proceso tiene un `CandidateProcessStatus`, pero no están conectados. | Pregunta abierta Q-03; no se resuelve ahora (REC-15 futuro). |
| H-24 | ⚪ | `SuperAdmin GET /api/v1/users` devuelve la lista entera sin paginar. | Backlog DET-06. |
| H-25 | ⚪ | Nombres de archivo de tests inconsistentes (`JobstatusTest.cs`, `AuthorizationPolicyTest.cs`, `RecruitmentEnumTest.cs`). | Cuando toques esos archivos, renombralos a `…Tests.cs`. |
| H-26 | 🟡 | `JobStatus.NameMaxLength` es **30** en el código y 100 en el backlog viejo. | Siempre usar la constante, nunca el número. |
| H-27 | 🟡 | `IEmailService` estaba pensado dentro de `Application/Recruitment/Interfaces`. El README dice que las interfaces de servicio que no tocan entidades van en `Application/Common/Interfaces`. | Va en `Common/Interfaces` (REC-11.2). |
| H-28 | 🟡 | **`ChangeUserStatus` y `GetUsers` no tienen tests** (en `Tests/Application/Users` sólo hay de Create/Login/Logout/Refresh/GetCurrentUser). Además `ChangeUserStatus` permite desactivar a otro SuperAdmin. | Tests de caracterización + regla de protección en **DET-01.5.a**. |
 
## B.3 Decisiones (las del backlog viejo, cerradas con mi recomendación, más las nuevas)
 
Marcadas ✅ las que ya están tomadas y 🟡 las que **te propongo y vos confirmás**. Si no estás de acuerdo con alguna, la discutimos antes de llegar al ticket que la usa.
 
| ID | Decisión | Estado |
|---|---|---|
| D-01 | `Delete` de catálogo = hard delete sólo si `IsInUseAsync` es `false`; si no, 409. "Dar de baja" = `IsActive` (`Activate/Deactivate`). | ✅ |
| D-02 | `CandidateProcessStatus.IsInitial`, uno solo por tenant; no se puede desactivar ni borrar el inicial. | 🟡 recomendado |
| D-03 | El usuario que solicita el borrado de un job sale de `ICurrentUserContext` (REC-00.5), no del DTO. | 🟡 recomendado |
| D-04 | Excepciones específicas (`DeletionNotRequestedException`, etc.) mapeadas a 409. No se mapea `InvalidOperationException` entera. | 🟡 recomendado |
| D-05 | Unicidad de nombres de catálogo **case-insensitive** (ya implementado en `CatalogRepository`). | ✅ |
| D-06 | Candidato: teléfono obligatorio (≤ 30), ubicación opcional (≤ 100), LinkedIn opcional (URL absoluta), DNI entre 1.000.000 y 99.999.999. | 🟡 recomendado |
| D-07 | Los `ProcessStepIds` de un job deben existir en el tenant y estar activos. | 🟡 recomendado |
| D-08 | Si falla el mail del apply, **no** se revierte la postulación: se loguea y se devuelve éxito. | 🟡 recomendado |
| D-09 | Un candidato no puede tener dos procesos en el mismo job: 409 con `SelectionProcessAlreadyExistsException`. | 🟡 recomendado |
| D-10 (revisada) | **Una migración por ticket de Infrastructure** que agrega entidades. | 🟡 nueva |
| D-11 (revisada) | El portal público resuelve el tenant **por slug** en la ruta, no por job global. El repositorio sigue recibiendo `tenantId` explícito. | 🟡 nueva |
| D-12 | El portal sólo ve jobs `IsActive && !cerrado`, sin datos sensibles (sin salarios ni cliente). | 🟡 recomendado |
| D-13 | `Job` referencia `ClientId` (FK a `Client`), no `ClientType + ClientName` sueltos. | 🟡 nueva |
| D-14 | `Job.IsActive=false` sólo cuando se **confirma el borrado** (soft delete, invisible: 404). "Cerrado" = `CloseDate != null`. Cerrado o borrado no se edita. | 🟡 nueva |
| D-15 | `Job.Description` (pública, ≤ 4000) además de `Observations` (interna). | 🟡 nueva |
| D-16 | Los salarios se interpretan en ARS mensual bruto (sin campo de moneda por ahora). | 🟡 nueva |
| D-17 | `Candidate.ConsentAcceptedAt`: el apply externo exige aceptar la política de privacidad. | 🟡 nueva |
| D-18 | Nombre de job único entre los jobs **abiertos** (no cerrados, no borrados) del **mismo cliente** en el tenant. | 🟡 nueva |
| D-19 | Referenciar un catálogo **inactivo** al crear/editar un job → `ValidationException`; inexistente u otro tenant → `KeyNotFoundException`. | 🟡 nueva |
| D-20 | Empleados (usuarios con rol `Employee`) se gestionan igual que los Recruiters, sólo por `Admin` del tenant; el `Employee` ve y edita sólo lo propio. El `Recruiter` no tiene acceso. | 🟡 nueva (ver Q-01) |
| D-21 | **Borrar candidatos y procesos de selección es acción de Admin** (`DELETE` con `RequireTenantAdmin`); crear y editar los hace el Recruiter. Son datos personales. | 🟡 nueva |
| D-22 | `SetJobSteps` lo puede hacer el Recruiter (antes sólo Admin). | 🟡 nueva |
 
## B.4 Preguntas abiertas para vos (no frenan el arranque)
 
| # | Pregunta | Mientras tanto asumo |
|---|---|---|
| Q-01 | "Creación de empleados en cada tenant": ¿te referís a **usuarios con rol Employee** que se loguean (es lo que cubre EMP-01), o también a la **ficha de empleado** (legajo con DNI, fecha de ingreso, área…) del módulo `Employees` del README? | EMP-01 = usuarios `Employee`. La ficha de RRHH queda como backlog (EMP-10) y la decidimos juntos. |
| Q-02 | ¿Quién puede crear `Employee`: sólo `Admin` o también `Recruiter` (por ejemplo al contratar)? | Sólo `Admin`. |
| Q-03 | ¿El avance del candidato se modela con `CandidateProcessStatus` (estados) o con el paso del pipeline del job (`JobStep`)? Hoy están desconectados. | Sólo estados; el paso queda para REC-15. |
| Q-04 | ¿El portal público debe mostrar salario? | No (D-12). |
 
---
 
# PARTE C — Orden de ejecución
 
## C.1 Mapa de tickets
 
| Bloque | Ticket | Qué es | Depende de | Tamaño |
|---|---|---|---|---|
| 0 | DOC-01 | Sincronizar docs con el repo | — | XS |
| 0 | DET-01.0 | Blindar `User.UpdateProfile` (Domain) | — | S |
| 1 | **DET-01.4** | `RecruitersController` (Api) **← acá estás** | DET-01.0 | M |
| 1 | DET-01.5 | SuperAdmin gestiona Admin/Recruiter (App + Api) | DET-01.0 | M |
| 1 | DET-01.6 | Operativa "olvidé mi contraseña" (doc) | 01.4, 01.5 | XS |
| 2 | **EMP-01.1 a .5** | Empleados (usuarios `Employee`) por tenant | DET-01.5 | L |
| 3 | SEC-01.1 / .2 | Tenant suspendido no entra | — | M |
| 4 | REC-00.5 | `ICurrentUserContext` | — | S |
| 4 | REC-00.6 | Excepciones nuevas + mapeo 409 | — | S |
| 5 | REC-03.x | SubArea | REC-02 | M |
| 5 | REC-04.x | Client | — | S |
| 5 | REC-05.x | ProcessStep | — | S |
| 5 | REC-06.x | SearchReason | — | S |
| 5 | REC-07.x | CandidateProcessStatus (+ inicial) | REC-00.6 | M |
| 6 | REC-12.x | Catálogos por defecto por tenant | REC-07 | M |
| 7 | REC-08.x | Job | REC-00.5, 00.6, 03–07 | XL |
| 8 | REC-09.x | Candidate | — | L |
| 8 | REC-10.x | SelectionProcess (+ historial) | REC-08, 09 | L |
| 9 | REC-11.x | Portal externo + email | REC-08, 09, 10, 12 | XL |
| 10 | Backlog futuro | DET-02…06, EMP-10, REC-13…18 | — | — |
 
## C.2 Ruta recomendada (una sola persona)
 
```text
DOC-01 → DET-01.0 → DET-01.4 → DET-01.5 → DET-01.6
  → EMP-01.1 → .2 → .3 → .4 → .5
  → SEC-01
  → REC-00.5 → REC-00.6
  → REC-03 → REC-04 → REC-05 → REC-06 → REC-07 → REC-12
  → REC-08 → REC-09 → REC-10 → REC-11
```
 
Regla de WIP: **un solo ticket "en curso"**. Si un ticket depende de otro, no lo movés hasta que la dependencia esté en Hecho.
 
## C.3 Definition of Done (para todos los tickets)
 
- [ ] Tests escritos primero, vistos en rojo por la razón correcta, y después en verde.
- [ ] Suite completa en verde (`dotnet test Tests/MateHR.Tests.csproj`).
- [ ] Sin warnings nuevos, sin `NotImplementedException` ni código muerto.
- [ ] DI actualizada si agregaste un caso de uso o servicio.
- [ ] `MappingConfigurationTests` (`AssertConfigurationIsValid`) en verde si agregaste un mapping.
- [ ] Migración creada y aplicada si el ticket agrega o cambia tablas.
- [ ] Sin lógica de EF en Application ni lógica de negocio en controllers.
- [ ] Commit con `ID capa: resumen` y el ticket actualizado con los nombres de tests y el comando que corriste.
 
 
---
 
# PARTE D — Tickets
 
Convenciones de lectura:
- 🧪 = tests (primero). 🛠️ = función (después). 📁 = archivos a crear/tocar.
- En los **primeros tickets de cada capa** te digo la carpeta completa. Después sólo el nombre del archivo: ya sabés dónde va (ver A.6).
- Las tablas de tests tienen 4 columnas: **nombre del test** · **qué necesitás** (datos de arranque) · **qué hacés** · **qué tiene que dar**.
 
---
 
## BLOQUE 0 — Higiene (rápido, antes de seguir)
 
### DOC-01 — Sincronizar la documentación con el repo
 
**Historia de usuario:** Como dev del equipo quiero que los docs reflejen lo que realmente está hecho, para no planificar sobre información vieja.
 
📁 **Tocá estos archivos** (no hay archivos nuevos de código):
- `Documentation/backlog_definitivo.md` → copiá acá este documento (hoy `Documentation/` está vacía).
- `ReadME.md` (raíz) → la tabla "Documentación" apunta a `Documentation/backlog.md`, que **no existe**. Apuntala a `Documentation/backlog_definitivo.md`. En "Módulos actuales" sumá `Recruitment (en curso)` y `Users/Auth`.
- `AGENTS.md` → §1 "fuente de verdad" y §11 "Estado de referencia": que digan que la fuente es `backlog_definitivo.md` y que REC-02 está completo.
- `backlog.md` y `backlog_detallado.md` (raíz) → no los borres todavía: movelos a `Documentation/archivo/` cuando confirmes que este documento te sirve.
 
🧪 **Tests:** no aplica (es documentación).
 
🛠️ **Qué hacés:**
1. Copiá el archivo y corregí los links del README.
2. En `AGENTS.md §11` dejá escrito el estado real de la sección B.1 de este documento.
3. Anotá en la primera línea del documento la fecha de la última revisión.
 
**Listo cuando**
- [ ] Ningún link del README apunta a un archivo inexistente.
- [ ] `AGENTS.md` y este documento dicen lo mismo sobre qué está hecho.
 
---
 
### DET-01.0 — Domain: blindar `User.UpdateProfile` (que sea atómico)
 
**Historia de usuario:** Como sistema quiero que `UpdateProfile` cambie **todo o nada**, para que un dato inválido no deje a un usuario a medio actualizar.
 
**Contexto (el problema):** hoy `UpdateProfile` asigna `FirstName`, después `LastName`, y recién después valida el email. Si el email es inválido, el nombre ya quedó cambiado. Los tests actuales no lo detectan porque mandan `"Ana"` y `"Pérez"`, que son **los mismos** valores con los que `CreateUser()` arma el usuario: el "estado conservado" se cumple por casualidad.
 
📁 **Tocá estos archivos:**
- `Tests/Domain/Users/Entities/UserTests.cs` (agregás tests; **no tocás los existentes**).
- `MateHR.Domain/Users/Entities/User.cs` (método `UpdateProfile`).
 
🧪 **Tests** (agregalos al final de `UserTests`). En todos arrancás con un usuario creado a mano **con datos distintos a los que vas a mandar**: `new User("Juan", "Gomez", "juan@mail.com", "hash-123", UserRole.Recruiter, Guid.NewGuid())`. Guardá antes de actuar: nombre, apellido, email, `SecurityStamp`, `UpdatedAt`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `UpdateProfile_WithInvalidLastName_DoesNotChangeFirstName` | Usuario "Juan Gomez". | `UpdateProfile("María", "", "maria@mail.com")` | Tira `ArgumentException` con `ParamName == "lastName"`. **`FirstName` sigue siendo "Juan"**; apellido, email, stamp y `UpdatedAt` iguales. |
| `UpdateProfile_WithTooLongLastName_DoesNotChangeFirstName` | Usuario "Juan Gomez"; apellido de `LastNameMaxLength + 1` caracteres. | `UpdateProfile("María", apellidoLargo, "maria@mail.com")` | `ArgumentException` (`lastName`); nada cambió. |
| `UpdateProfile_WithInvalidEmail_DoesNotChangeNames` | Usuario "Juan Gomez". | `UpdateProfile("María", "Gómez", "mail-invalido")` | `ArgumentException` (`email`); **nombre y apellido siguen "Juan" y "Gomez"**; stamp igual. |
| `UpdateProfile_WithEmptyEmail_DoesNotChangeNames` | Ídem. | `UpdateProfile("María", "Gómez", "   ")` | `ArgumentException` (`email`); nada cambió. |
| `UpdateProfile_WithTooLongEmail_DoesNotChangeNames` | Ídem; mail de `EmailMaxLength + 1` caracteres válido en formato (`aaaa…@mail.com`). | `UpdateProfile("María", "Gómez", mailLargo)` | `ArgumentException` (`email`); nada cambió. |
| `UpdateProfile_WithInvalidFirstName_DoesNotChangeLastNameNorEmail` | Ídem. | `UpdateProfile("   ", "Gómez", "maria@mail.com")` | `ArgumentException` (`firstName`); apellido y email intactos. |
| `UpdateProfile_WithValidData_TrimsNames` | Usuario "Juan Gomez". | `UpdateProfile("  María  ", "  Gómez  ", "maria@mail.com")` | `FirstName == "María"`, `LastName == "Gómez"`. |
 
**Cómo los verificás:** los 6 primeros **deben salir en rojo hoy** (si alguno sale verde, está mal armado: revisá que los datos sean distintos a los originales). El último debería salir verde ya.
 
🛠️ **La función (`UpdateProfile`), paso a paso:**
1. Validá el nombre y guardalo en una variable local (no en la propiedad).
2. Validá el apellido y guardalo en otra variable local.
3. Validá y normalizá el email y guardalo en otra variable local.
4. Recién cuando las tres pasaron, asigná `FirstName` y `LastName`.
5. Si el email normalizado es distinto al actual: asigná el email y rotá `SecurityStamp`.
6. Seteá `UpdatedAt = DateTimeOffset.UtcNow`.
 
**Trampas**
- Las excepciones tienen que seguir diciendo qué parámetro falló (`firstName`, `lastName`, `email`): los tests viejos lo verifican.
- No toques `ChangePassword`, `Activate`, `Deactivate` ni el constructor.
 
**Listo cuando**
- [ ] Los 7 tests nuevos en verde y los 20+ de `UserTests` existentes siguen en verde.
- [ ] `dotnet test Tests/MateHR.Tests.csproj --filter "FullyQualifiedName~UserTests"`.
 
---
 
## BLOQUE 1 — Terminar DET-01 (Gestión de Recruiters + Admin/SuperAdmin)
 
> Épica DET-01: **TenantAdmin** crea/gestiona los Recruiters de su tenant; **Recruiter** ve el listado y edita sólo lo suyo; **SuperAdmin** ve y activa/desactiva Admins y Recruiters de cualquier tenant.
> Decisiones cerradas: el tenant sale del token (nunca del body), el rol `Recruiter` se fija en el servidor, el email es único **global**, sin hard delete, activar/desactivar es idempotente, cualquier cambio de email/contraseña/estado invalida las sesiones.
> Hecho: DET-01.1 (dominio), DET-01.2 (repo), DET-01.3 (use cases). **Te faltan DET-01.4, .5 y .6.**
 
---
 
### DET-01.4 — Api: `RecruitersController` + tests  ← **estás acá**
 
**Historia de usuario:** Como **TenantAdmin** quiero crear, listar, ver, editar y activar/desactivar los recruiters de mi tenant por API; como **Recruiter** quiero ver el listado y editar **sólo mis propios datos**.
 
**Depende de:** DET-01.3 (use cases ya registrados en `AddUsers()`), DET-01.0.
 
📁 **Creá estos archivos** (carpetas completas, es el primer ticket de Api del bloque):
- `MateHR.Api/Controllers/v1/Recruitment/RecruitersController.cs`
- `Tests/Api/Controllers/v1/Recruitment/RecruitersControllerTests.cs`
 
No hace falta tocar `CustomWebApplicationFactory`: `SeedUser(email, password, UserRole.Recruiter, tenantId)` ya te sirve para sembrar recruiters.
 
**Qué tenés que saber antes de escribir los tests**
- Constante en la clase de tests: `RecruitersPath = "/api/v1/recruitment/recruiters"`.
- Para "mismo tenant" usá **un único `Guid tenantId`** que le pasás a todos los `SeedUser` y al cliente. Para "otro tenant" otro `Guid` distinto.
- `CreateClientAs(UserRole.Admin, tenantId)` te da un cliente autenticado como Admin de ese tenant (crea un usuario `admin@test.com`). Para el Recruiter que necesitás con **id conocido** (self-update) usá `SeedUser(...)` y después `CreateAuthenticatedClient(user)`.
- Usá una sola `CustomWebApplicationFactory` por clase de test (`IClassFixture`) como en `AreasControllerTests`; cada test siembra emails distintos para no pisarse.
- Los 201 deben traer header `Location` terminando en `/recruiters/{id}`.
 
🧪 **Tests** — agrupados, todos obligatorios:
 
**Autenticación y roles**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAll_WithoutToken_Returns401` | Cliente sin token (`CreateClientWithoutCookies`). | `GET /recruiters` | 401 |
| `GetAll_WithEmployeeToken_Returns403` | Cliente `CreateClientAs(Employee, tenantId)`. | `GET /recruiters` | 403 |
| `GetAll_WithRecruiterToken_Returns200` | Recruiter del tenant (cliente). | `GET /recruiters` | 200 |
| `GetAll_WithAdminToken_Returns200` | Admin del tenant. | `GET /recruiters` | 200 |
| `GetAll_WithSuperAdminToken_Returns403` | Cliente SuperAdmin (sin tenant). | `GET /recruiters` | 403 (SuperAdmin no opera recruitment: DEC-REC-3) |
 
**Crear**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Create_WithRecruiterToken_Returns403` | Cliente Recruiter. | `POST` con body válido (nombre, apellido, email, password de 8+). | 403 |
| `Create_WithAdminToken_Returns201WithLocation` | Cliente Admin del tenant. | `POST` con body válido. | 201, `Location` a `/recruiters/{id}`, body con `role == "Recruiter"`, `tenantId` del admin, `isActive == true`. Y **el body no trae `passwordHash` ni `securityStamp`.** |
| `Create_BodyWithRoleAndTenantId_IgnoresThemAndCreatesRecruiter` | Cliente Admin; body válido + propiedades extra `"role":"Admin"` y `"tenantId":"<otro guid>"`. | `POST` | 201; el response sigue diciendo `Recruiter` y el tenant **del token**. (El DTO no tiene esas propiedades: este test te protege de que alguien las agregue.) |
| `Create_DuplicateEmail_Returns409` | Admin; ya existe un usuario con ese email **en cualquier tenant** (sembralo en otro tenant). | `POST` con ese email | 409 |
| `Create_InvalidBody_Returns400WithErrors` | Admin; body con nombre vacío, email sin `@`, password de 3 caracteres. | `POST` | 400 y el JSON trae `errors` con los campos. |
| `Create_ThenLogin_WithTheNewPassword_Works` | Admin; body válido con password conocida. | `POST` y después `POST /api/v1/auth/login` con ese email/password | Login 200. (Prueba que la password se hasheó bien.) |
 
**Listar y ver**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAll_ReturnsOnlyRecruitersOfMyTenant` | Tenant A con 2 recruiters, tenant B con 1, y 1 Admin en A. Cliente Admin de A. | `GET` | 200; items = 2 (sólo Recruiters, sólo de A); `totalCount == 2`. |
| `GetAll_WithPaging_ReturnsRequestedPage` | 25 recruiters en A. Admin de A. | `GET ?pageNumber=2&pageSize=10` | 200; 10 items; total 25; número de página 2. |
| `GetAll_AsRecruiter_IncludeInactiveFlagIsIgnored` | En A: 1 activo y 1 inactivo (sembrá y desactivá). Cliente Recruiter de A. | `GET ?includeInactive=true` | 200 **sin** el inactivo. |
| `GetAll_AsAdmin_IncludeInactiveReturnsInactive` | Ídem con Admin. | `GET ?includeInactive=true` | 200 **con** el inactivo. |
| `GetById_AsRecruiter_ActiveRecruiter_Returns200` | Recruiter activo en A. Cliente Recruiter de A. | `GET /{id}` | 200 |
| `GetById_AsRecruiter_InactiveRecruiter_Returns404` | Recruiter inactivo en A. Cliente Recruiter de A. | `GET /{id}` | 404 |
| `GetById_AsAdmin_InactiveRecruiter_Returns200` | Ídem con Admin. | `GET /{id}` | 200 |
| `GetById_UnknownId_Returns404` | Admin. | `GET /{Guid.NewGuid()}` | 404 |
| `GetById_RecruiterOfOtherTenant_Returns404` | Recruiter en B. Admin de A. | `GET /{idDelDeB}` | 404 (aislamiento) |
| `GetById_UserWithAdminRole_Returns404` | Un usuario Admin en A. Admin de A. | `GET /{idDelAdmin}` | 404 (el endpoint sólo ve Recruiters) |
 
**Editar**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Update_RecruiterEditsOwnData_Returns200` | Recruiter sembrado; cliente = ese recruiter (`CreateAuthenticatedClient`). | `PUT /{suPropioId}` con nombre/apellido nuevos y su mismo email. | 200 con los datos nuevos. |
| `Update_RecruiterEditsAnotherRecruiter_Returns403` | Dos recruiters en A; cliente = el primero. | `PUT /{idDelSegundo}` | 403 |
| `Update_AdminEditsAnyRecruiterOfTenant_Returns200` | Recruiter en A; Admin de A. | `PUT /{id}` | 200 |
| `Update_UnknownId_AsAdmin_Returns404` | Admin. | `PUT /{Guid.NewGuid()}` | 404 |
| `Update_RecruiterOfOtherTenant_AsAdmin_Returns404` | Recruiter en B; Admin de A. | `PUT /{idDelDeB}` | 404 |
| `Update_EmailOfAnotherUser_Returns409` | Dos usuarios; mandás el email del otro. | `PUT` | 409 |
| `Update_SameEmailAsSelf_Returns200` | Recruiter; mandás su mismo email (con mayúsculas). | `PUT` | 200 (no choca consigo mismo) |
| `Update_InvalidBody_Returns400` | Body con nombre vacío. | `PUT` | 400 |
| `Update_WithoutPassword_KeepsOldPassword` | Recruiter con password `secreta123`. | `PUT` sin `password` (o vacía) y después login con `secreta123`. | Login 200. |
| `Update_WithNewPassword_ChangesPassword` | Idem. | `PUT` con `password` nueva y después login con la vieja y con la nueva. | Login con la vieja 401; con la nueva 200. |
 
**Activar / desactivar**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Deactivate_AsRecruiter_Returns403` | Cliente Recruiter. | `PATCH /{id}/deactivate` | 403 |
| `Activate_AsRecruiter_Returns403` | Cliente Recruiter. | `PATCH /{id}/activate` | 403 |
| `Deactivate_AsAdmin_Returns200AndInactive` | Recruiter activo en A; Admin de A. | `PATCH /{id}/deactivate` | 200 con `isActive == false` |
| `Deactivate_Twice_StaysOk` | Ídem. | `PATCH deactivate` dos veces | Las dos 200 (idempotente) |
| `Activate_AsAdmin_Returns200AndActive` | Recruiter inactivo en A. | `PATCH /{id}/activate` | 200 con `isActive == true` |
| `Activate_Twice_StaysOk` | Ídem. | `PATCH activate` dos veces | Las dos 200 |
| `ActivateOrDeactivate_UnknownId_Returns404` | Admin. | `PATCH` con id inexistente (los dos endpoints) | 404 |
| `ActivateOrDeactivate_OtherTenantRecruiter_Returns404` | Recruiter en B; Admin de A. | `PATCH` sobre ese id | 404 |
| `Deactivate_ThenLogin_Returns401` | Recruiter con password conocida; Admin lo desactiva. | Login con ese recruiter | 401 (usuario inactivo no entra). |
 
**Cómo los verificás en rojo:** como el controller no existe, todos van a dar 404 (ruta) en vez de lo esperado. Eso es el rojo correcto. Si te da error de compilación, es que te falta algún `using` o un nombre de DTO.
 
🛠️ **El controller, paso a paso:**
1. Clase `RecruitersController : ControllerBase`, `public`, con `[ApiController]`, `[Route("api/v1/recruitment/recruiters")]`, `[Produces("application/json")]` y `[Authorize(Policy = AuthPolicies.RequireRecruiter)]` (esa policy cubre Admin **y** Recruiter).
2. Constructor con **sólo interfaces**: `ICreateRecruiter`, `IUpdateRecruiter`, `IGetRecruiterById`, `IGetRecruiters`, `IActivateRecruiter`, `IDeactivateRecruiter`. Campos `private readonly`. Nada de repositorios, ni `DbContext`, ni `try/catch`.
3. Dos métodos privados de ayuda:
   - uno que lea el id del usuario del claim `AuthClaims.UserId` y lo parsee a `Guid` (devuelve `null` si falta o está mal formado: **nunca debe dar 500**);
   - otro que diga si el usuario es Admin (`User.IsInRole(AuthPolicies.AdminRole)`).
4. `GET` (lista): recibe `[FromQuery] GetRecruitersRequest`. **Si no es Admin, forzá `IncludeInactive = false`.** Devuelve `Ok`.
5. `GET {id:guid}`: ejecutá el use case; **si no es Admin y el recruiter está inactivo, devolvé `NotFound()`**; si no, `Ok`.
6. `POST`: con `[Authorize(Policy = AuthPolicies.RequireTenantAdmin)]` a nivel método (se combina con el de la clase: queda Admin). Devuelve `CreatedAtAction(nameof(GetById), new { id = created.Id }, created)`.
7. `PUT {id:guid}`: si no es Admin y el `id` no es el del usuario logueado (o no se pudo leer el claim) → `Forbid()`. Si pasa, ejecutá el use case y devolvé `Ok`.
8. `PATCH {id:guid}/activate` y `PATCH {id:guid}/deactivate`: ambos con `RequireTenantAdmin`, devuelven `Ok`.
9. Agregá `[ProducesResponseType]` para 200/201/400/401/403/404/409 como en `AreasController`.
 
**Trampas**
- El orden en `PUT` importa: primero la regla de self-update (403), después el use case. Un Recruiter editando a otro **debe dar 403 aunque el id no exista**.
- `Admin` pasa `RequireRecruiter`, pero en el claim sigue siendo `Admin`: por eso `IsInRole` y no comparar contra "Recruiter".
- Los errores (404, 409, 400) los traduce el `ExceptionMiddleware`; el controller **no** arma respuestas de error a mano.
- El PUT del Recruiter sobre su propio email rota su `SecurityStamp`: su token queda inválido en el próximo request. Es el comportamiento esperado, no un bug.
 
**Listo cuando**
- [ ] Los tests de arriba en verde (`--filter "FullyQualifiedName~RecruitersControllerTests"`).
- [ ] El controller no tiene lógica de negocio ni acceso a datos.
- [ ] Suite completa en verde.
- [ ] Probado a mano en Swagger/Postman con un Admin y un Recruiter reales.
 
---
 
### DET-01.5 — SuperAdmin gestiona Admins y Recruiters (Application + Api)
 
**Historia de usuario:** Como **SuperAdmin** quiero ver usuarios por tenant y rol, editar sus datos básicos y activarlos/desactivarlos (Admins y Recruiters, y más adelante Employees), **sin poder tocar a otros SuperAdmin**, para operar la plataforma y bloquear cuentas.
 
**Depende de:** DET-01.2 y DET-01.0.
 
> Hallazgo (H-28): `ChangeUserStatus` y `GetUsers` **no tienen tests** en `Tests/Application/Users`. Antes de cambiarlos les escribimos tests de caracterización (describen lo que hacen hoy). Si alguno falla, hablamos.
 
#### DET-01.5.a — Application + tests
 
📁 **Creá estos archivos** (carpetas completas):
- `MateHR.Application/Users/DTOs/UpdateUserRequest.cs` → `FirstName`, `LastName`, `Email`, `Password?` (todas `public`, strings inicializados en vacío, password nullable).
- `MateHR.Application/Users/Validators/UpdateUserRequestValidator.cs` (público).
- `MateHR.Application/Users/Interfaces/IUpdateUser.cs` y `IGetUserById.cs`.
- `MateHR.Application/Users/Commands/UpdateUser.cs`.
- `MateHR.Application/Users/Queries/GetUserById.cs`.
- Registro en `MateHR.Application/Users/DependencyInjection.cs`.
- Tests: `Tests/Application/Users/Commands/UpdateUserTests.cs`, `Tests/Application/Users/Commands/ChangeUserStatusTests.cs`, `Tests/Application/Users/Queries/GetUserByIdTests.cs`, `Tests/Application/Users/Queries/GetUsersTests.cs`.
- Tocás: `MateHR.Application/Users/Commands/ChangeUserStatus.cs`.
 
🧪 **Tests**
 
*`GetUsersTests` (caracterización)*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_WithTenantAndRole_ForwardsFiltersToRepository` | Repo mock; request `TenantId=X`, `Role=Recruiter`. | `ExecuteAsync` | Se llamó `GetUsersAsync(X, Recruiter, ct)` una vez y devuelve la lista mapeada. |
| `ExecuteAsync_WithoutFilters_PassesNulls` | Request vacío. | `ExecuteAsync` | Repo llamado con `null, null`. |
 
*`GetUserByIdTests`*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ExistingUser_ReturnsMappedResponse` | Repo devuelve un Admin. | `ExecuteAsync(id)` | `UserResponse` con los datos; **sin hash ni stamp** (revisá que `UserResponse` no los tenga). |
| `ExecuteAsync_UnknownId_ThrowsKeyNotFoundException` | Repo lanza `KeyNotFoundException`. | `ExecuteAsync` | Propaga `KeyNotFoundException`. |
 
*`ChangeUserStatusTests` (caracterización + regla nueva)*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ActiveUser_Deactivate_PersistsAndInvalidatesStamp` | Usuario Recruiter activo; request `IsActive=false`. | `ExecuteAsync` | `UpdateUserAsync` 1 vez, usuario inactivo, `Invalidate(id)` 1 vez. |
| `ExecuteAsync_InactiveUser_Activate_PersistsAndInvalidatesStamp` | Usuario inactivo; `IsActive=true`. | `ExecuteAsync` | Queda activo, persiste, invalida. |
| `ExecuteAsync_AlreadyInTargetState_IsIdempotent` | Usuario activo; `IsActive=true`. | `ExecuteAsync` | No lanza, devuelve activo. |
| `ExecuteAsync_UnknownUser_ThrowsKeyNotFoundException` | Repo lanza `KeyNotFoundException`. | `ExecuteAsync` | Propaga; **nunca** se llama `UpdateUserAsync`. |
| `ExecuteAsync_TargetIsSuperAdmin_ThrowsUnauthorizedAccessException` | Usuario con rol `SuperAdmin` (sin tenant). | `ExecuteAsync` con cualquier `IsActive` | `UnauthorizedAccessException`; no persiste, no invalida. |
| `ExecuteAsync_TargetIsAdmin_Works` | Usuario Admin. | `ExecuteAsync` | Funciona (la regla sólo protege a SuperAdmin). |
 
*`UpdateUserTests`*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ValidData_UpdatesProfileAndPersists` | Admin existente, request válido sin cambiar mail ni password. | `ExecuteAsync(id, request)` | `UpdateUserAsync` 1 vez; nombre/apellido nuevos; `Invalidate(id)`. |
| `ExecuteAsync_NewFreeEmail_ChangesEmailAndChecksUniquenessExcludingSelf` | Request con mail nuevo. | `ExecuteAsync` | Se llamó `ExistsByEmailAsync(mail, id, ct)` (con el id propio); mail actualizado. |
| `ExecuteAsync_EmailOfAnotherUser_ThrowsEmailAlreadyExistsException` | `ExistsByEmailAsync(…, id)` devuelve `true`. | `ExecuteAsync` | `EmailAlreadyExistsException`; no persiste. |
| `ExecuteAsync_SameEmailWithDifferentCase_DoesNotCheckUniqueness` | Request con el mismo mail en MAYÚSCULAS. | `ExecuteAsync` | No chequea unicidad (es el mismo normalizado) y no lanza. |
| `ExecuteAsync_WithPassword_HashesAndChangesPassword` | Request con `Password`; hasher mock devuelve `"hash-nuevo"`. | `ExecuteAsync` | Se llamó `Hash(passwordPlano)`; el usuario quedó con `"hash-nuevo"`; **nunca** se guarda el texto plano. |
| `ExecuteAsync_WithBlankPassword_DoesNotChangePassword` | `Password = "  "` o `null`. | `ExecuteAsync` | `Hash` **no** se llama. |
| `ExecuteAsync_TargetIsSuperAdmin_ThrowsUnauthorizedAccessException` | Usuario SuperAdmin. | `ExecuteAsync` | `UnauthorizedAccessException`; no persiste. |
| `ExecuteAsync_UnknownUser_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | Propaga. |
| `ExecuteAsync_InvalidRequest_ThrowsValidationException` | Nombre vacío / email inválido / password de 3. | `ExecuteAsync` | `ValidationException`; no toca el repo (`Times.Never`). |
 
🛠️ **Funciones, paso a paso**
 
- **`GetUserById`**: pedí el usuario al repo (`GetByIdAsync`, que ya lanza `KeyNotFoundException`) y mapealo a `UserResponse`.
- **`ChangeUserStatus`** (modificar): después de traer el usuario y **antes** de mutar, si el rol es `SuperAdmin` lanzá `UnauthorizedAccessException` con un mensaje claro. El resto queda igual (chequear estado antes de llamar al dominio, porque `Activate/Deactivate` del dominio tiran si ya están en ese estado).
- **`UpdateUser`**: validar DTO → traer usuario → si es SuperAdmin → `UnauthorizedAccessException` → normalizar email → si cambió, chequear `ExistsByEmailAsync(email, id)` → `UpdateProfile` → si viene password, hashear y `ChangePassword` → `UpdateUserAsync` → `Invalidate(id)` → mapear. Es casi idéntico a `UpdateRecruiter` **sin** el chequeo de tenant y rol Recruiter.
- **Validador**: nombres y email con las mismas constantes de `User` (`FirstNameMaxLength`, etc.), password 8–128 sólo si viene.
- Registrá `IUpdateUser` y `IGetUserById` en `AddUsers()`.
 
**Trampas**
- `UnauthorizedAccessException` → 403 por el middleware. Es lo que querés para "no podés operar sobre un SuperAdmin".
- No reutilices `UpdateRecruiter`: tiene reglas de tenant que acá no aplican.
 
**Listo cuando**
- [ ] Tests nuevos y de caracterización en verde.
- [ ] Mapping `User → UserResponse` sigue válido.
 
#### DET-01.5.b — Api + tests
 
📁 **Tocás:**
- `MateHR.Api/Controllers/v1/UsersController.cs`
- `Tests/Api/Controllers/v1/UsersControllerTests.cs` (agregás; no modificás los existentes)
 
Agregás al controller: `GET {id:guid}` y `PUT {id:guid}`; y cambiás el `Create` para devolver `CreatedAtAction(nameof(GetById), …)` en vez de `Created("/api/v1/auth/me", …)` (hoy el `Location` apunta a "me", que es el usuario logueado, no al creado).
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAll_ByTenantAndRole_ReturnsOnlyThoseUsers` | Tenant A con 2 Recruiters y 1 Admin; tenant B con 1 Recruiter. Cliente SuperAdmin. | `GET /api/v1/users?tenantId=A&role=Recruiter` | 200; sólo los 2 Recruiters de A. |
| `GetAll_ByRoleAdmin_ReturnsAdmins` | Varios Admins en distintos tenants. | `GET ?role=Admin` | 200; sólo Admins. |
| `GetById_ExistingUser_Returns200` | Un Recruiter sembrado. | `GET /{id}` | 200 con sus datos, sin hash ni stamp. |
| `GetById_UnknownId_Returns404` | — | `GET /{Guid.NewGuid()}` | 404 |
| `ChangeStatus_DeactivateRecruiter_Returns200Inactive` | Recruiter activo. | `PATCH /{id}/status` con `{"isActive":false}` | 200 con `isActive:false` |
| `ChangeStatus_ActivateAdmin_Returns200Active` | Admin inactivo. | `PATCH` con `{"isActive":true}` | 200 con `isActive:true` |
| `ChangeStatus_TargetSuperAdmin_Returns403` | Otro SuperAdmin sembrado. | `PATCH /{id}/status` | 403 |
| `Update_AdminOrRecruiter_Returns200` | Un Recruiter. | `PUT /{id}` con datos nuevos | 200 actualizado |
| `Update_DuplicateEmail_Returns409` | Dos usuarios. | `PUT` con el mail del otro | 409 |
| `Update_TargetSuperAdmin_Returns403` | Otro SuperAdmin. | `PUT` | 403 |
| `Update_WithNewPassword_ChangesPasswordAndClosesOldSessions` | Recruiter con password conocida. | `PUT` con password nueva; después login con vieja y nueva | Vieja 401; nueva 200 |
| `Update_InvalidBody_Returns400` | — | `PUT` con nombre vacío | 400 |
| `Create_Returns201WithLocationToNewUser` | Cliente SuperAdmin; body válido con tenant existente. | `POST` | 201 y `Location` termina en `/users/{idNuevo}` |
| `AnyEndpoint_WithAdminToken_Returns403` | Cliente Admin de un tenant. | `GET`, `POST`, `PUT`, `PATCH` sobre `/users` | 403 en todos |
| `AnyEndpoint_WithoutToken_Returns401` | Sin token. | Ídem | 401 |
 
> Si algún test **existente** de `UsersControllerTests` afirma el `Location` viejo (`/api/v1/auth/me`), **avisame antes de tocarlo**: es un cambio de contrato y lo decidimos juntos.
 
🛠️ **Paso a paso**
1. Inyectá `IGetUserById` y `IUpdateUser` en el constructor.
2. `GET {id:guid}` → `Ok(await _getUserById…)`.
3. `PUT {id:guid}` con `[FromBody] UpdateUserRequest` → `Ok(…)`.
4. `Create` → `CreatedAtAction(nameof(GetById), new { id = created.Id }, created)`.
5. Agregá `ProducesResponseType` para 200/400/401/403/404/409.
 
**Listo cuando**
- [ ] Tests de `UsersControllerTests` (nuevos y viejos) en verde.
- [ ] Un SuperAdmin no puede operar sobre otro SuperAdmin (testeado).
 
---
 
### DET-01.6 — Operativa "Olvidé mi contraseña" (documentación) + backlog futuro
 
**Historia de usuario:** Como equipo quiero dejar escrito cómo se resuelve hoy un olvido de contraseña y qué falta para automatizarlo.
 
📁 **Tocás:** `Documentation/operativa-password.md` (archivo nuevo, una página).
 
🧪 **Tests:** no aplica; lo validás a mano con Postman.
 
🛠️ **Qué escribís en el documento**
1. **Hoy (sin código nuevo):**
   - Recruiter olvidó su clave → avisa al **TenantAdmin** → el Admin hace `PUT /api/v1/recruitment/recruiters/{id}` con una `password` nueva → el sistema la hashea, rota el `SecurityStamp` y cierra las sesiones.
   - Employee olvidó su clave → mismo flujo con `PUT /api/v1/employees/{id}` (cuando exista EMP-01).
   - TenantAdmin olvidó su clave → avisa al **SuperAdmin** → `PUT /api/v1/users/{id}`.
2. **Límites:** no hay "forzar cambio en el próximo login", ni mail automático, ni autoservicio.
3. **Tarjetas futuras:** DET-02 (forzar cambio), DET-03 (autoservicio con token), DET-04 (mails), DET-05 (cambiar la propia contraseña pidiendo la actual). Están en el Bloque 10.
 
**Listo cuando**
- [ ] Probaste a mano el reset de un Recruiter y el login con la clave nueva.
- [ ] Las 4 tarjetas futuras están cargadas en Asana.
 
 
---
 
## BLOQUE 2 — EMP-01: Creación de empleados por tenant (el requerimiento que quedó pendiente)
 
**Épica EMP-01 · Gestión de Empleados (usuarios `Employee`) por tenant**
 
**Historia de usuario (épica):** Como **TenantAdmin** quiero dar de alta, listar, ver, editar y activar/desactivar a los empleados de mi tenant (usuarios con rol `Employee` que pueden loguearse), para que cada persona de mi empresa tenga su acceso a MateHR. Como **Employee** quiero ver y editar **sólo mis propios datos**. Como **SuperAdmin** quiero poder ver y activar/desactivar empleados de cualquier tenant.
 
**Alcance (lo que asumo — ver Q-01/Q-02):** sólo la **cuenta de usuario** (rol `Employee`). La **ficha de RRHH** del empleado (legajo, fecha de ingreso, área, etc.) es otra cosa y queda en EMP-10 del backlog futuro.
 
**Decisiones (D-20):**
- Ruta tenant-scoped: `/api/v1/employees`. El tenant sale del token. `Role = Employee` y `TenantId` se fijan en el servidor, **nunca** del body.
- **Admin**: crea, lista, ve (activos e inactivos), edita a cualquiera y activa/desactiva.
- **Employee**: sólo `GET /{suId}` y `PUT /{suId}`; no lista ni crea ni activa. Si pide otro id → 403.
- **Recruiter**: sin acceso (403).
- Email único **global** (como en DET-01). Contraseña 8–128, siempre hasheada.
- Activar/desactivar idempotente, sin hard delete, y cada cambio invalida el `SecurityStamp`.
- Sin entidad ni migración nueva: se reutiliza `User`, `IUserRepository` y `UserResponse`.
 
**Por qué clonamos en vez de generalizar:** los use cases de Recruiter y de Employee son casi idénticos. Para no romper código en verde, ahora los **copiás** con el rol cambiado. Cuando aparezca un tercer rol gestionado por tenant, hacemos el refactor a "TenantUser genérico" con la suite como red de seguridad (regla de tres).
 
**Depende de:** DET-01.5 (para que el SuperAdmin ya pueda editar/activar usuarios), DET-01.0.
 
---
 
### EMP-01.1 — Domain + tests (sin código de producción nuevo)
 
**Historia de usuario:** Como sistema quiero confirmar que `User` ya soporta el rol `Employee` con todas sus reglas.
 
📁 **Tocás:** `Tests/Domain/Users/Entities/UserTests.cs` (agregás tests). **No** hay archivos de producción.
 
🧪 **Tests** (si ya existe uno equivalente en `UserTests`, **no lo dupliques**):
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_EmployeeWithTenant_CreatesActiveEmployee` | Datos válidos, `UserRole.Employee`, un `Guid` de tenant. | `new User(...)` | `Role == Employee`, `TenantId == tenant`, `IsActive == true`, `SecurityStamp` no vacío. |
| `Constructor_EmployeeWithoutTenant_ThrowsArgumentException` | Idem pero `tenantId = null`. | `new User(...)` | `ArgumentException` (`tenantId`). |
| `UpdateProfile_OnEmployee_UpdatesProfile` | Employee creado. | `UpdateProfile` con datos válidos | Se actualiza y no cambia el rol. |
 
🛠️ **Función:** ninguna. Si algún test sale en rojo, es un bug de dominio y lo vemos juntos.
 
**Listo cuando:** [ ] los 3 tests en verde.
 
---
 
### EMP-01.2 — Infrastructure + tests (sin código de producción nuevo)
 
**Historia de usuario:** Como sistema quiero listar empleados de un tenant con paginación y búsqueda.
 
📁 **Tocás:** `Tests/Infrastructure/Persistance/Repositories/UserRepositoryTests.cs` (agregás tests). `GetByTenantAndRolePagedAsync` ya recibe el rol, así que **no hay producción nueva**.
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetByTenantAndRolePagedAsync_EmployeeRole_ReturnsOnlyEmployeesOfTenant` | Tenant A: 3 Employees, 2 Recruiters, 1 Admin. Tenant B: 2 Employees. | `GetByTenantAndRolePagedAsync(A, Employee, null, true, 1, 10)` | 3 items, `TotalCount == 3`. |
| `GetByTenantAndRolePagedAsync_EmployeeRole_ExcludesInactiveByDefault` | A: 2 Employees activos + 1 inactivo. | `includeInactive = false` | 2 items; con `true`, 3. |
| `GetByTenantAndRolePagedAsync_EmployeeRole_SearchesByNameLastNameAndEmail` | Employees "Ana Pérez (ana@x.com)" y "Juan Gómez (juan@x.com)". | `search = "pérez"`, luego `"JUAN@X"` | Cada búsqueda trae sólo el que corresponde (insensible a mayúsculas). |
| `GetByTenantAndRolePagedAsync_EmployeeRole_PagesAndOrdersByLastNameThenFirstName` | 25 Employees con apellidos distintos. | Página 2, tamaño 10 | 10 items, total 25, orden alfabético por apellido y nombre. |
 
**Listo cuando:** [ ] los 4 tests en verde sin tocar producción.
 
---
 
### EMP-01.3 — Application + tests
 
**Historia de usuario:** Como TenantAdmin quiero casos de uso para crear, editar, activar, desactivar, ver y listar empleados de mi tenant.
 
📁 **Creá estos archivos** (calcados de los de Recruiter, sólo cambia el rol; carpetas completas porque es la primera vez que los armás para este rol):
- `MateHR.Application/Users/DTOs/CreateEmployeeDto.cs`, `UpdateEmployeeDto.cs`, `GetEmployeesRequest.cs`
- `MateHR.Application/Users/Validators/CreateEmployeeDtoValidator.cs`, `UpdateEmployeeDtoValidator.cs`, `GetEmployeesRequestValidator.cs`
- `MateHR.Application/Users/Interfaces/ICreateEmployee.cs`, `IUpdateEmployee.cs`, `IActivateEmployee.cs`, `IDeactivateEmployee.cs`, `IGetEmployeeById.cs`, `IGetEmployees.cs`
- `MateHR.Application/Users/Commands/Employee/CreateEmployee.cs`, `UpdateEmployee.cs`, `ActivateEmployee.cs`, `DeactivateEmployee.cs`
- `MateHR.Application/Users/Queries/Employee/GetEmployeeById.cs`, `GetEmployees.cs`
- Registro en `MateHR.Application/Users/DependencyInjection.cs`.
- Tests en `Tests/Application/Users/Employees/`: `CreateEmployeeTests.cs`, `UpdateEmployeeTests.cs`, `ActivateDeactivateEmployeeTests.cs`, `GetEmployeeTests.cs`, `GetEmployeesTests.cs`, `EmployeeValidatorsTests.cs`.
 
**Tip:** abrí los tests de `Tests/Application/Users/Recruiters/` al lado y usalos de molde: mismos mocks (`IUserRepository`, `ITenantContext`, `IPasswordHasher`, `IUserSecurityStampValidator`, `TestMapper`), mismos pasos.
 
🧪 **Tests** (todos con `tenantId` en el contexto salvo que se indique lo contrario)
 
*CreateEmployeeTests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ValidDto_CreatesEmployeeWithRoleAndTenantFromContext` | DTO válido; `ExistsByEmailAsync` devuelve `false`; hasher mock devuelve `"hash"`; `CreateUserAsync` devuelve lo que recibe. | `ExecuteAsync` | Repo recibió un `User` con `Role == Employee`, `TenantId == tenantId`, `IsActive`, `PasswordHash == "hash"`; `Invalidate(id)` 1 vez; response mapeado sin hash ni stamp. |
| `ExecuteAsync_EmailWithSpacesAndUppercase_IsNormalized` | DTO con `"  ANA@MAIL.COM "`. | `ExecuteAsync` | Se chequeó `ExistsByEmailAsync("ana@mail.com")` y se creó con ese mail. |
| `ExecuteAsync_PlainPassword_IsNeverStored` | DTO con password `"secreta123"`. | `ExecuteAsync` | `Hash("secreta123")` 1 vez y el usuario guardado **no** tiene la clave en texto plano. |
| `ExecuteAsync_DuplicateEmail_ThrowsEmailAlreadyExistsException` | `ExistsByEmailAsync` → `true`. | `ExecuteAsync` | `EmailAlreadyExistsException`; `CreateUserAsync` `Times.Never`. |
| `ExecuteAsync_NoTenantInContext_ThrowsUnauthorizedAccessException` | `CurrentTenantId = null`. | `ExecuteAsync` | `UnauthorizedAccessException`; repo sin llamadas. |
| `ExecuteAsync_InvalidDto_ThrowsValidationException` | Un `[Theory]`: nombre vacío, apellido vacío, email inválido, password de 7, password de 129. | `ExecuteAsync` | `ValidationException`; repo sin llamadas. |
| `ExecuteAsync_PassesCancellationToken` | Un `CancellationToken` propio. | `ExecuteAsync(dto, token)` | El repo recibió **ese** token. |
 
*UpdateEmployeeTests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_EmployeeOfTenant_UpdatesProfile` | Employee de A; DTO con nombre/apellido nuevos, mismo mail, sin password. | `ExecuteAsync(id, dto)` | `UpdateUserAsync` 1 vez; datos nuevos; `Invalidate(id)`. |
| `ExecuteAsync_NewFreeEmail_ChecksUniquenessExcludingSelf` | Mail nuevo. | `ExecuteAsync` | `ExistsByEmailAsync(mail, id, ct)` llamado con el id propio; mail actualizado. |
| `ExecuteAsync_EmailOfAnotherUser_ThrowsEmailAlreadyExistsException` | `ExistsByEmailAsync(…, id)` → `true`. | `ExecuteAsync` | `EmailAlreadyExistsException`; no persiste. |
| `ExecuteAsync_SameEmailDifferentCase_DoesNotThrow` | Mismo mail en mayúsculas. | `ExecuteAsync` | No lanza ni chequea unicidad. |
| `ExecuteAsync_WithPassword_HashesAndChangesPassword` | DTO con password. | `ExecuteAsync` | `Hash` 1 vez; el hash nuevo queda en el usuario. |
| `ExecuteAsync_WithBlankPassword_DoesNotChangePassword` | `Password = null` y `"  "`. | `ExecuteAsync` | `Hash` nunca se llama. |
| `ExecuteAsync_UnknownId_ThrowsKeyNotFoundException` | Repo lanza `KeyNotFoundException`. | `ExecuteAsync` | Propaga. |
| `ExecuteAsync_EmployeeOfOtherTenant_ThrowsKeyNotFoundException` | Usuario Employee de B; contexto A. | `ExecuteAsync` | `KeyNotFoundException`; no persiste. |
| `ExecuteAsync_UserWithOtherRole_ThrowsKeyNotFoundException` | Usuario Recruiter del mismo tenant. | `ExecuteAsync` | `KeyNotFoundException` (un Recruiter no se edita por acá). |
| `ExecuteAsync_NoTenantInContext_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException`. |
| `ExecuteAsync_InvalidDto_ThrowsValidationException` | Nombre vacío, mail inválido, password corta. | `ExecuteAsync` | `ValidationException`; repo sin llamadas. |
 
*ActivateDeactivateEmployeeTests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Activate_InactiveEmployee_ActivatesPersistsAndInvalidates` | Employee inactivo. | `Activate.ExecuteAsync(id)` | `IsActive == true`, persiste, `Invalidate(id)`. |
| `Activate_AlreadyActive_IsIdempotent` | Employee activo. | `Activate` | No lanza; devuelve activo; **no** llama al método de dominio (que tiraría). |
| `Deactivate_ActiveEmployee_DeactivatesPersistsAndInvalidates` | Employee activo. | `Deactivate` | Inactivo, persiste, invalida. |
| `Deactivate_AlreadyInactive_IsIdempotent` | Inactivo. | `Deactivate` | No lanza. |
| `ActivateOrDeactivate_UnknownOrOtherTenantOrOtherRole_ThrowsKeyNotFoundException` | `[Theory]` con los 3 casos. | Los dos use cases | `KeyNotFoundException`. |
| `ActivateOrDeactivate_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | Los dos | `UnauthorizedAccessException`. |
 
*GetEmployeeTests / GetEmployeesTests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetById_EmployeeOfTenant_ReturnsMappedResponse` | Employee de A. | `GetEmployeeById` | `UserResponse` mapeado. |
| `GetById_UnknownOtherTenantOrOtherRole_ThrowsKeyNotFoundException` | `[Theory]`. | `GetEmployeeById` | `KeyNotFoundException`. |
| `GetEmployees_ForwardsFiltersAndPagingToRepository` | Request `pageNumber=2, pageSize=10, search="ana", includeInactive=false`. | `GetEmployees` | Repo llamado con `(tenantId, Employee, "ana", false, 2, 10, ct)`; `PagedResult` mapeado con el total. |
| `GetEmployees_InvalidPaging_ThrowsValidationException` | `[Theory]`: página 0, tamaño 0, tamaño 101. | `GetEmployees` | `ValidationException`; repo sin llamadas. |
| `GetEmployees_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `GetEmployees` | `UnauthorizedAccessException`. |
 
*EmployeeValidatorsTests* (opcional pero recomendado): nombre/apellido en el máximo exacto pasan y en máximo+1 fallan; password de 8 y de 128 pasan, de 7 y 129 fallan; en `UpdateEmployeeDto` la password nula es válida.
 
🛠️ **Funciones, paso a paso (de a una, empezando por `CreateEmployee`)**
- **`CreateEmployee`**: validar DTO → tenant (o `UnauthorizedAccessException`) → email `Trim().ToLowerInvariant()` → `ExistsByEmailAsync(email)` ⇒ `EmailAlreadyExistsException` → `new User(nombre, apellido, email, hasher.Hash(password), UserRole.Employee, tenantId)` → `CreateUserAsync` → `stampValidator.Invalidate(id)` → mapear.
- **`UpdateEmployee`**: validar → tenant → `GetByIdAsync` → si `TenantId != tenant` o `Role != Employee` ⇒ `KeyNotFoundException` → si el email normalizado cambió, `ExistsByEmailAsync(email, id)` ⇒ 409 → `UpdateProfile` → si hay password no vacía, `ChangePassword(hasher.Hash(...))` → `UpdateUserAsync` → `Invalidate` → mapear.
- **`ActivateEmployee` / `DeactivateEmployee`**: tenant → get + chequeo de tenant/rol → **si ya está en ese estado devolvés mapeado sin tocar el dominio** → si no, `Activate(now)`/`Deactivate(now)` → `UpdateUserAsync` → `Invalidate` → mapear.
- **`GetEmployeeById`**: tenant → get + chequeo tenant/rol → mapear.
- **`GetEmployees`**: validar paginación → tenant → `GetByTenantAndRolePagedAsync(tenant, Employee, search, includeInactive, page, size)` → armar `PagedResult<UserResponse>`.
- Registrá las 6 interfaces en `AddUsers()`.
 
**Trampas**
- El repo de usuarios **no filtra por tenant en `GetByIdAsync`**: el chequeo `TenantId`/`Role` después del get es obligatorio, si no un admin ve empleados de otro tenant.
- `Activate/Deactivate` del dominio tiran si ya están en ese estado: chequeá `IsActive` antes.
- Usá `ValidateAsync(dto, ct)` respetando el token.
 
**Listo cuando**
- [ ] Todos los tests de `Tests/Application/Users/Employees` en verde.
- [ ] `MappingConfigurationTests` en verde.
- [ ] Los 6 casos de uso registrados en DI.
 
---
 
### EMP-01.4 — Api + tests
 
**Historia de usuario:** Como TenantAdmin quiero gestionar empleados por API; como Employee quiero ver y editar sólo mis datos.
 
📁 **Creá / tocá:**
- `MateHR.Api/Controllers/v1/EmployeesController.cs` (carpeta `v1`, no `Recruitment`: es del módulo Employees)
- `MateHR.Api/Authorization/AuthPolicies.cs` → agregá `RequireEmployee` (nombre de la policy) y `EmployeeRole = "Employee"`.
- `MateHR.Api/Program.cs` → registrá la policy `RequireEmployee` = roles `Admin` y `Employee` (igual que `RequireRecruiter` con `Admin` y `Recruiter`).
- `Tests/Api/Controllers/v1/EmployeesControllerTests.cs`
- Tests de policy: agregá en `Tests/Api/Recruitment/AuthorizationPolicyTest.cs`.
 
🧪 **Tests**
 
*Policy*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `RequireEmployee_WithEmployeeToken_Passes` | Token Employee. | Pegarle a un endpoint con esa policy | No 401/403. |
| `RequireEmployee_WithAdminToken_Passes` | Token Admin. | Idem | Pasa. |
| `RequireEmployee_WithRecruiterToken_Returns403` | Token Recruiter. | Idem | 403. |
 
*Roles y acceso (ruta `/api/v1/employees`)*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAll_WithoutToken_Returns401` | Sin token. | `GET /` | 401 |
| `GetAll_WithRecruiterToken_Returns403` | Cliente Recruiter. | `GET /` | 403 |
| `GetAll_WithEmployeeToken_Returns403` | Cliente Employee. | `GET /` | 403 (el empleado no lista a los demás) |
| `GetAll_WithAdminToken_Returns200` | Admin. | `GET /` | 200 |
| `GetAll_WithSuperAdminToken_Returns403` | SuperAdmin. | `GET /` | 403 |
 
*Crear*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Create_WithAdminToken_Returns201WithLocation` | Admin; body válido. | `POST` | 201, `Location` a `/employees/{id}`, `role == "Employee"`, tenant del token, `isActive`, sin hash ni stamp. |
| `Create_WithEmployeeOrRecruiterToken_Returns403` | Clientes Employee y Recruiter. | `POST` | 403 en ambos. |
| `Create_BodyWithRoleAndTenantId_IgnoresThem` | Body con `"role":"Admin"` y `"tenantId":"<otro>"`. | `POST` | 201 con `Employee` y tenant del token. |
| `Create_DuplicateEmail_Returns409` | Mail ya usado en otro tenant. | `POST` | 409 |
| `Create_InvalidBody_Returns400WithErrors` | Body inválido. | `POST` | 400 con `errors`. |
| `Create_ThenLogin_Works` | Password conocida. | `POST` y login | Login 200. |
 
*Listar y ver*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAll_ReturnsOnlyEmployeesOfMyTenant` | A: 2 Employees + 1 Recruiter; B: 1 Employee. Admin de A. | `GET` | 2 items, total 2. |
| `GetAll_WithPaging_ReturnsRequestedPage` | 25 Employees. | `?pageNumber=2&pageSize=10` | 10 items, total 25. |
| `GetAll_IncludeInactive_OnlyForAdmin` | 1 activo + 1 inactivo. Admin. | `?includeInactive=true` | Trae ambos; sin el flag, sólo el activo. |
| `GetById_AsAdmin_ActiveOrInactive_Returns200` | Employee activo e inactivo. | `GET /{id}` | 200 en ambos. |
| `GetById_AsEmployee_OwnId_Returns200` | Employee sembrado, cliente = ese employee. | `GET /{suId}` | 200 |
| `GetById_AsEmployee_OtherEmployeeId_Returns403` | Dos employees. | `GET /{idDelOtro}` | 403 |
| `GetById_UnknownId_AsAdmin_Returns404` | Admin. | `GET /{Guid.NewGuid()}` | 404 |
| `GetById_OtherTenantOrOtherRole_AsAdmin_Returns404` | Employee en B; Recruiter en A. Admin de A. | `GET` a ambos ids | 404 |
 
*Editar*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Update_EmployeeEditsOwnData_Returns200` | Employee con cliente propio. | `PUT /{suId}` | 200 con datos nuevos. |
| `Update_EmployeeEditsAnotherEmployee_Returns403` | Dos employees. | `PUT /{idDelOtro}` | 403 (aunque el id no exista) |
| `Update_AdminEditsAnyEmployeeOfTenant_Returns200` | Admin. | `PUT` | 200 |
| `Update_RecruiterToken_Returns403` | Recruiter. | `PUT` | 403 |
| `Update_UnknownId_AsAdmin_Returns404` | Admin. | `PUT` | 404 |
| `Update_EmailOfAnotherUser_Returns409` | Dos usuarios. | `PUT` con el mail del otro | 409 |
| `Update_InvalidBody_Returns400` | Nombre vacío. | `PUT` | 400 |
| `Update_WithoutPassword_KeepsOldPassword` | Password `secreta123`. | `PUT` sin password y login | Login 200. |
| `Update_WithNewPassword_ChangesPassword` | Idem. | `PUT` con password nueva y logins | Vieja 401, nueva 200. |
 
*Activar / desactivar*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ActivateOrDeactivate_WithEmployeeOrRecruiterToken_Returns403` | Clientes Employee y Recruiter. | `PATCH activate/deactivate` | 403 |
| `Deactivate_AsAdmin_Returns200Inactive` | Employee activo. | `PATCH /{id}/deactivate` | 200, `isActive:false` |
| `Activate_AsAdmin_Returns200Active` | Employee inactivo. | `PATCH /{id}/activate` | 200, `isActive:true` |
| `ActivateAndDeactivate_Twice_AreIdempotent` | Idem. | Repetir cada uno | Siempre 200. |
| `ActivateOrDeactivate_UnknownOrOtherTenant_Returns404` | Ids inexistente y de otro tenant. | `PATCH` | 404 |
| `Deactivate_ThenLogin_Returns401` | Employee con password conocida. | Desactivar y loguear | 401 |
 
🛠️ **El controller, paso a paso**
1. `[ApiController]`, `[Route("api/v1/employees")]`, `[Produces("application/json")]` y `[Authorize(Policy = AuthPolicies.RequireEmployee)]` a nivel clase.
2. Constructor con las 6 interfaces `…Employee…`.
3. Mismos dos helpers que en `RecruitersController` (id del claim y "es Admin").
4. `GET` lista: **método con `[Authorize(Policy = RequireTenantAdmin)]`** (el Employee no lista). Devuelve `Ok`.
5. `GET {id:guid}`: si no es Admin y `id != userId` → `Forbid()`. Después `Ok`.
6. `POST`: `RequireTenantAdmin`, `CreatedAtAction(nameof(GetById), …)`.
7. `PUT {id:guid}`: igual que Recruiters (si no es Admin y no es el propio id → `Forbid()`).
8. `PATCH {id}/activate` y `/deactivate`: `RequireTenantAdmin`, `Ok`.
 
**Trampas**
- `[Authorize]` de clase + método **se suman (AND)**: por eso el `GET` lista queda en "sólo Admin" aunque la clase deje pasar a Employee.
- Un Employee que pide un id ajeno recibe 403 **antes** de ejecutar el use case.
 
**Listo cuando**
- [ ] Todos los tests en verde + suite completa.
- [ ] Probado en Swagger: Admin crea Employee, el Employee se loguea y edita sólo lo suyo.
 
---
 
### EMP-01.5 — SuperAdmin ve/gestiona Employees (tests de caracterización)
 
**Historia de usuario:** Como SuperAdmin quiero listar y activar/desactivar empleados de cualquier tenant.
 
📁 **Tocás:** `Tests/Api/Controllers/v1/UsersControllerTests.cs` (sólo agregás). Producción: nada, lo cubre DET-01.5.
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAll_ByRoleEmployee_ReturnsEmployees` | Employees en 2 tenants. SuperAdmin. | `GET /api/v1/users?role=Employee&tenantId=A` | Sólo los Employees de A. |
| `ChangeStatus_DeactivateEmployee_Returns200` | Employee activo. | `PATCH /{id}/status` `{isActive:false}` | 200 inactivo; el login de ese empleado da 401. |
| `Update_Employee_Returns200` | Employee. | `PUT /{id}` | 200 |
 
**Listo cuando:** [ ] 3 tests en verde.
 
---
 
## BLOQUE 3 — SEC-01: Un tenant suspendido no puede entrar
 
**Épica SEC-01 · Bloqueo por estado de tenant**
 
**Historia de usuario (épica):** Como SuperAdmin quiero que, cuando suspendo o doy de baja un tenant, **ninguno** de sus usuarios pueda loguearse ni seguir usando sus tokens, para poder cortar el servicio por impago o baja.
 
**Por qué (H-04):** hoy `LoginUser` sólo mira que el usuario esté activo. `Tenant.Status` (`Active / Inactive / Suspended`) no se consulta en ningún lado del login ni de los requests.
 
**Estrategia:** replicar lo que ya hacés con el `SecurityStamp`: un validador con caché corta (30 s) y un middleware que lo consulta. Abrí `IUserSecurityStampValidator`, su implementación en `Infrastructure/Services` y `SecurityStampValidationMiddleware` como molde.
 
**Depende de:** nada (independiente de lo demás). Prioridad media-alta: hacelo antes de abrir el portal público.
 
### SEC-01.1 — Domain + tests
 
📁 **Creá:**
- `MateHR.Domain/Exceptions/TenantNotActiveException.cs` (público; recibe el id del tenant; mensaje claro; propiedad `TenantId`).
- Tocás: `Tests/Domain/Exceptions/ExceptionsTests.cs` (agregás).
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `TenantNotActiveException_StoresTenantId` | Un `Guid`. | Construir | `TenantId` igual al pasado. |
| `TenantNotActiveException_MessageMentionsTenant` | Idem. | Leer `Message` | No vacío y contiene el id. |
 
🛠️ **Función:** la clase, heredando de `Exception`. Nada más.
 
### SEC-01.2 — Infrastructure + tests
 
📁 **Creá:**
- `MateHR.Application/Tenants/Interfaces/ITenantStatusValidator.cs` → `Task<bool> IsActiveAsync(Guid tenantId, CancellationToken)` y `void Invalidate(Guid tenantId)`. (Va en Application porque no expone entidades.)
- `MateHR.Infrastructure/Services/TenantStatusValidator.cs` → implementación con `IMemoryCache` (30 s) igual que `UserSecurityStampValidator`.
- Registro en `MateHR.Infrastructure/DependencyInjection.cs`.
- `Tests/Infrastructure/Services/TenantStatusValidatorTests.cs`.
 
🧪 **Tests** (usá el mismo armado que `UserSecurityStampValidatorTests`)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `IsActiveAsync_ActiveTenant_ReturnsTrue` | Tenant `Active` sembrado en la base en memoria. | `IsActiveAsync(id)` | `true` |
| `IsActiveAsync_SuspendedTenant_ReturnsFalse` | Tenant `Suspended`. | `IsActiveAsync` | `false` |
| `IsActiveAsync_InactiveTenant_ReturnsFalse` | Tenant `Inactive`. | `IsActiveAsync` | `false` |
| `IsActiveAsync_UnknownTenant_ReturnsFalse` | Id inexistente. | `IsActiveAsync` | `false` (no tira excepción) |
| `IsActiveAsync_SecondCallWithinTtl_UsesCache` | Tenant activo; después lo cambiás a Suspended **directo en la base**. | Llamar dos veces seguidas | Las dos `true` (la segunda salió del caché). |
| `Invalidate_ClearsCache_NextCallReadsDatabase` | Idem + `Invalidate(id)` entre llamadas. | Llamar, invalidar, llamar | Primera `true`, segunda `false`. |
 
🛠️ **Función:** buscar el tenant por id (con `AsNoTracking`, sin lanzar si no existe), calcular `Status == Active`, guardar en caché por clave `tenant-status:{id}` con vencimiento de 30 s; `Invalidate` borra la clave.
 
### SEC-01.3 — Application + tests
 
📁 **Tocás:**
- `MateHR.Application/Users/Commands/LoginUser.cs` y `RefreshAccessToken.cs` (agregan chequeo de tenant).
- `MateHR.Application/Tenants/Commands/ChangeStatusTenant.cs` (invalida el caché).
- Sus tests: `Tests/Application/Users/Commands/LoginUserTests.cs`, `RefreshAccessTokenTests.cs`, `Tests/Application/Tenants/Commands/ChangeStatusTenantTests.cs`.
 
> Al agregar una dependencia al constructor de esos casos de uso, los tests existentes **dejan de compilar** donde hacen `new LoginUser(...)`. Es válido arreglarles **sólo el constructor** (pasarle un mock más). No cambies ninguna aserción vieja.
 
🧪 **Tests nuevos**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `LoginUser_TenantSuspended_ThrowsTenantNotActiveException` | Usuario válido con tenant; validator mock `IsActiveAsync → false`; credenciales correctas. | `ExecuteAsync` | `TenantNotActiveException`; **no** se crea refresh token. |
| `LoginUser_TenantInactive_ThrowsTenantNotActiveException` | Idem. | `ExecuteAsync` | Idem. |
| `LoginUser_TenantActive_Succeeds` | `IsActiveAsync → true`. | `ExecuteAsync` | Login normal. |
| `LoginUser_SuperAdmin_DoesNotCheckTenant` | Usuario SuperAdmin (sin tenant). | `ExecuteAsync` | Login OK y el validator `Times.Never`. |
| `LoginUser_WrongPasswordOnSuspendedTenant_ThrowsInvalidCredentials` | Password incorrecta, tenant suspendido. | `ExecuteAsync` | `InvalidCredentialsException` (no se filtra el estado del tenant a quien no se autenticó). |
| `RefreshAccessToken_TenantSuspended_ThrowsTenantNotActiveException` | Refresh válido, tenant suspendido. | `ExecuteAsync` | `TenantNotActiveException`. |
| `ChangeStatusTenant_Executed_InvalidatesTenantStatusCache` | Tenant existente; cualquier estado nuevo. | `ExecuteAsync` | `Invalidate(tenantId)` 1 vez. |
 
🛠️ **Funciones**
- **`LoginUser`:** después de verificar credenciales **y** `CanAuthenticate()`, si `user.TenantId` tiene valor y `IsActiveAsync` da `false` → `TenantNotActiveException`. El orden importa: primero credenciales, después tenant.
- **`RefreshAccessToken`:** mismo chequeo antes de emitir el token nuevo.
- **`ChangeStatusTenant`:** después de actualizar el estado, `Invalidate(tenantId)`.
 
### SEC-01.4 — Api + tests
 
📁 **Tocás:**
- `MateHR.Api/Middleware/SecurityStampValidationMiddleware.cs` (o un middleware nuevo `TenantStatusValidationMiddleware.cs` — preferible, uno por responsabilidad; se registra **justo después** del de stamp en `Program.cs`).
- `MateHR.Api/Middleware/ExceptionMiddleware.cs` → mapear `TenantNotActiveException` a **403**.
- `Tests/Api/Middleware/ExceptionMiddlewareTests.cs` y `Tests/Api/Controllers/v1/AuthControllerTests.cs`.
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `InvokeAsync_TenantNotActiveException_Returns403` | Middleware con un `next` que lanza la excepción. | `InvokeAsync` | 403 |
| `Login_UserOfSuspendedTenant_Returns403` | Tenant sembrado `Suspended`, usuario con password conocida. | `POST /auth/login` | 403 |
| `AuthenticatedRequest_AfterTenantIsSuspended_Returns401` | Admin logueado; después suspendés el tenant (por la API de SuperAdmin, que invalida el caché). | Request autenticado con el mismo token | 401 o 403 (definí uno y dejalo fijo; recomiendo 403 con mensaje del tenant). |
| `AuthenticatedRequest_SuperAdmin_NotAffected` | SuperAdmin. | Cualquier request | 200 |
| `AuthenticatedRequest_TenantReactivated_WorksAgain` | Suspendido y luego reactivado. | Request nuevo | 200 |
 
🛠️ **Función del middleware:** si no hay usuario autenticado o el endpoint es anónimo → seguí; leé el claim del tenant (mirá `AuthClaims`); si no tiene tenant (SuperAdmin) → seguí; si `IsActiveAsync(tenantId)` es `false` → respondé 403 con un JSON `message` + `traceId` (mismo formato que el middleware de stamp).
 
**Listo cuando (todo SEC-01)**
- [ ] Un tenant suspendido no puede loguearse ni usar tokens ya emitidos (máx. 30 s de demora por el caché, salvo que el cambio pase por `ChangeStatusTenant`, que invalida al instante).
- [ ] SuperAdmin sigue operando.
 
 
---
 
## BLOQUE 4 — Cimientos que faltan para Recruitment
 
### REC-00.5 — `ICurrentUserContext` (quién es el usuario logueado)
 
**Historia de usuario:** Como sistema quiero saber **quién** hace la request dentro de los casos de uso (por ejemplo, quién solicita el borrado de un job) sin ensuciar los DTOs con un `userId` que el cliente podría falsear.
 
**Depende de:** nada. **Lo usa:** REC-08 (D-03) y, más adelante, mover la regla de self-update fuera del controller (H-19).
 
> Molde: mirá cómo está hecho `ITenantContext` + `TenantContext` + `TenantContextMiddleware`. Esto es lo mismo pero con el id del usuario.
 
#### Domain
📁 `MateHR.Domain/Users/Interfaces/ICurrentUserContext.cs` → interfaz pública con **sólo el getter** `Guid? CurrentUserId` (como `ITenantContext`: el setter vive en la implementación para que ningún caso de uso pueda cambiarlo).
🧪 Sin tests (es una interfaz).
 
#### Infrastructure + tests
📁 Creá `MateHR.Infrastructure/Services/CurrentUserContext.cs` (implementa la interfaz y agrega un método para setear el id) y `Tests/Infrastructure/Services/CurrentUserContextTests.cs`. Registralo `Scoped` en `Infrastructure/DependencyInjection.cs` como **ambas cosas** (la interfaz y la clase concreta, igual que `TenantContext`).
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `CurrentUserId_Default_IsNull` | Instancia nueva. | Leer `CurrentUserId` | `null` |
| `SetUser_ValidId_ExposesIt` | Un `Guid`. | `SetUser(id)` y leer | Devuelve ese id. |
| `SetUser_Null_ClearsIt` | Primero un id, después `null`. | `SetUser(null)` | `null` |
 
#### Api + tests
📁 Tocás `TenantContextMiddleware.cs` (o creás `CurrentUserContextMiddleware.cs` si preferís una responsabilidad por middleware) para que, si el request está autenticado y trae el claim `AuthClaims.UserId` parseable, llame a `SetUser`. Tests en `Tests/Api/Middleware/`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `InvokeAsync_AuthenticatedUserWithValidClaim_SetsCurrentUser` | `DefaultHttpContext` con un `ClaimsPrincipal` con el claim del id. | Invocar el middleware | El contexto quedó con ese id y se llamó a `next`. |
| `InvokeAsync_Anonymous_LeavesCurrentUserNull` | Request sin usuario. | Invocar | `null` y se llamó a `next`. |
| `InvokeAsync_MalformedUserIdClaim_LeavesNullAndDoesNotThrow` | Claim con texto no-guid. | Invocar | `null`, sin excepción. |
 
**Listo cuando:** [ ] 6 tests en verde; [ ] el contexto se resuelve por DI en un test de integración (cualquier `ControllerTests` existente sigue verde).
 
---
 
### REC-00.6 — Excepciones de negocio nuevas de Recruitment + mapeo a 409
 
**Historia de usuario:** Como API quiero devolver 409 con un mensaje claro en los casos de negocio nuevos, para que ninguno termine en 500 (D-04, H-02, H-17).
 
**Depende de:** nada.
 
#### Domain + tests
📁 Creá en `MateHR.Domain/Recruitment/Exceptions/`:
- `DeletionNotRequestedException.cs` (recibe `jobId`; propiedad `JobId`)
- `SelectionProcessAlreadyExistsException.cs` (recibe `jobId` y `candidateId`)
- `InitialStatusNotConfiguredException.cs` (sin parámetros: "el tenant no tiene estado inicial")
- `InitialStatusProtectedException.cs` (recibe el id del estado: "no se puede desactivar/borrar el estado inicial")
 
Tests en `Tests/Domain/Exceptions/ExceptionsTests.cs` (o `Tests/Domain/Recruitment/Exceptions/`).
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `DeletionNotRequestedException_StoresJobIdAndHasMessage` | Un `Guid`. | Construir | `JobId` correcto; mensaje no vacío. |
| `SelectionProcessAlreadyExistsException_StoresBothIds` | Dos `Guid`. | Construir | Las dos propiedades correctas. |
| `InitialStatusNotConfiguredException_HasMessage` | — | Construir | Mensaje no vacío. |
| `InitialStatusProtectedException_StoresStatusId` | Un `Guid`. | Construir | `StatusId` correcto. |
 
#### Api + tests
📁 Tocás `MateHR.Api/Middleware/ExceptionMiddleware.cs`: agregá las 4 excepciones al `switch` con **409** (`DeletionNotRequestedException`, `SelectionProcessAlreadyExistsException`, `InitialStatusNotConfiguredException`, `InitialStatusProtectedException`). Tests en `Tests/Api/Middleware/ExceptionMiddlewareTests.cs`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `InvokeAsync_DeletionNotRequestedException_Returns409` | Middleware con `next` que lanza la excepción. | `InvokeAsync` | 409 con `message`. |
| `InvokeAsync_SelectionProcessAlreadyExistsException_Returns409` | Idem. | Idem | 409 |
| `InvokeAsync_InitialStatusNotConfiguredException_Returns409` | Idem. | Idem | 409 |
| `InvokeAsync_InitialStatusProtectedException_Returns409` | Idem. | Idem | 409 |
| `InvokeAsync_GenericInvalidOperationException_StillReturns500` | `InvalidOperationException` pelada. | Idem | 500 (**no** se mapea: es el test que te protege de volver al "mapear todo a 409"). |
 
**Listo cuando:** [ ] 9 tests en verde.
 
---
 
## BLOQUE 5 — Catálogos de Recruitment (REC-03 a REC-07)
 
### El molde de catálogo (lo usás 5 veces; ya lo hiciste con `JobStatus` y `Area`)
 
`JobStatus` y `Area` están **completos y con tests**: son tu molde vivo. Para cada catálogo nuevo abrís `Area` + sus tests al lado y los clonás cambiando el nombre de la entidad. Acá está la lista completa de tests del molde, para que sepas qué tiene que cubrir cada catálogo. `<E>` = nombre de la entidad.
 
**Qué hereda cada capa**
- Domain: `<E> : ICatalogEntity` (`Id`, `TenantId`, `Name`, `IsActive`, `Rename`, `Activate`, `Deactivate`). Constructor privado vacío para EF. `NameMaxLength` como constante pública. `IsActive` nace en `true`. Activar/desactivar **idempotentes**.
- Infrastructure: `I<E>Repository : ICatalogRepository<<E>>` en Domain; `<E>Repository : CatalogRepository<<E>>, I<E>Repository` con sólo el constructor `: base(context)`; `<E>Configuration`; `DbSet` en `ApplicationDbContext`; migración `Add<E>Entity`.
- Application: 7 casos de uso (`Create`, `Update`, `Delete`, `GetById`, `GetAll`, `Activate`, `Deactivate`), DTOs, 3 validadores, mapping, DI.
- Api: controller con 7 endpoints.
 
#### 🧪 Tests del molde — Domain (`<E>Tests`)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_ValidData_SetsIdTenantNameAndIsActive` | `tenantId` válido, nombre "Ventas". | `new <E>(...)` | `Id` no vacío, `TenantId` correcto, `Name == "Ventas"`, `IsActive == true`. |
| `Constructor_TwoInstances_HaveDifferentIds` | Dos instancias. | Comparar ids | Distintos. |
| `Constructor_EmptyTenant_ThrowsArgumentException` | `Guid.Empty`. | Construir | `ArgumentException` |
| `Constructor_BlankName_ThrowsArgumentException` | `[Theory]`: `""`, `"   "`, `null`. | Construir | `ArgumentException` |
| `Constructor_NameWithSpaces_TrimsName` | `"  Ventas  "`. | Construir | `Name == "Ventas"` |
| `Constructor_NameTooLong_ThrowsArgumentException` | Nombre de `NameMaxLength + 1`. | Construir | `ArgumentException` |
| `Constructor_NameExactlyMaxLength_Works` | Nombre de `NameMaxLength`. | Construir | No lanza. |
| `Rename_ValidName_TrimsAndChangesName` | Entidad creada; `"  Nuevo  "`. | `Rename` | `Name == "Nuevo"` |
| `Rename_BlankOrTooLong_ThrowsAndKeepsName` | `[Theory]`: vacío, espacios, `Max+1`. | `Rename` | `ArgumentException`; el nombre anterior se conserva. |
| `Deactivate_ActiveEntity_SetsInactive` | Entidad nueva. | `Deactivate()` | `IsActive == false` |
| `Activate_InactiveEntity_SetsActive` | Entidad desactivada. | `Activate()` | `IsActive == true` |
| `ActivateAndDeactivate_AreIdempotent` | Entidad. | `Activate()` dos veces, `Deactivate()` dos veces | No lanza; el estado final es el esperado. |
 
#### 🧪 Tests del molde — Infrastructure (`<E>RepositoryTests`, con `InMemoryDbContextFactory`)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetByIdAsync_Existing_ReturnsEntity` | Una fila en tenant A. | `GetByIdAsync(A, id)` | La entidad. |
| `GetByIdAsync_UnknownId_ThrowsKeyNotFoundException` | Nada sembrado. | `GetByIdAsync(A, idRandom)` | `KeyNotFoundException` |
| `GetByIdAsync_OtherTenant_ThrowsKeyNotFoundException` | Fila en B. | `GetByIdAsync(A, id)` | `KeyNotFoundException` (aislamiento) |
| `GetAllAsync_ReturnsOnlyTenantItemsWithPaging` | 25 en A, 5 en B. | `GetAllAsync(A, 1, 10)` | 10 items, `TotalCount == 25`, ninguno de B. |
| `GetAllAsync_LastPage_ReturnsRemaining` | 25 en A. | Página 3 de tamaño 10 | 5 items, total 25. |
| `GetAllAsync_OrdersByNameThenId` | Nombres "Zeta", "Alfa", "Beta" (y dos iguales para el desempate). | `GetAllAsync` | Orden alfabético; empate por id. |
| `GetAllAsync_ExcludesInactiveByDefault` | 2 activas + 1 inactiva. | `GetAllAsync(A, 1, 10)` | 2 items, total 2. |
| `GetAllAsync_IncludeInactive_ReturnsAll` | Ídem. | `includeInactive: true` | 3 items, total 3. |
| `NameExistsAsync_ExistingName_ReturnsTrue` | "Ventas" en A. | `NameExistsAsync(A, "Ventas", null)` | `true` |
| `NameExistsAsync_DifferentCaseAndSpaces_ReturnsTrue` | "Ventas" en A. | `"  VENTAS  "` | `true` (D-05) |
| `NameExistsAsync_ExcludingOwnId_ReturnsFalse` | "Ventas" con id X. | `NameExistsAsync(A, "Ventas", X)` | `false` |
| `NameExistsAsync_OtherTenant_ReturnsFalse` | "Ventas" en A. | Consultar en B | `false` |
| `NameExistsAsync_InactiveEntity_ReturnsTrue` | "Ventas" inactiva. | `NameExistsAsync` | `true` (los inactivos reservan el nombre) |
| `CreateAsync_Persists` | Entidad nueva. | `CreateAsync` | Queda en la base. |
| `RenameAsync_ChangesAndPersists` | Fila existente. | `RenameAsync(A, id, "  Nuevo ")` | Persistido como "Nuevo". |
| `RenameAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `RenameAsync` | `KeyNotFoundException` |
| `SetActiveAsync_False_ThenTrue_Persists` | Fila activa. | `SetActiveAsync(A, id, false)` y luego `true` | Refleja cada estado. |
| `SetActiveAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `SetActiveAsync` | `KeyNotFoundException` |
| `DeleteAsync_Removes` | Fila existente. | `DeleteAsync(A, id)` | Ya no está. |
| `DeleteAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `DeleteAsync` | `KeyNotFoundException` |
| `IsInUseAsync_Default_ReturnsFalse` | Fila. | `IsInUseAsync` | `false` (hasta que REC-08.2 lo override). |
 
#### 🧪 Tests del molde — Application (un archivo por caso de uso)
 
*Create<E>Tests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ValidDto_CreatesWithTrimmedNameAndTenant` | DTO `"  Ventas  "`; tenant A; `NameExistsAsync → false`. | `ExecuteAsync` | `CreateAsync` 1 vez con tenant A y nombre `"Ventas"`; response mapeado. |
| `ExecuteAsync_DuplicateName_ThrowsDuplicateEntityNameException` | `NameExistsAsync → true`. | `ExecuteAsync` | `DuplicateEntityNameException`; `CreateAsync` `Times.Never`. |
| `ExecuteAsync_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException`; repo sin llamadas. |
| `ExecuteAsync_InvalidDto_ThrowsValidationException` | `[Theory]` nombre vacío y `Max+1`. | `ExecuteAsync` | `ValidationException`; repo sin llamadas. |
 
*Update<E>Tests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ExistingEntity_RenamesWithTrimmedName` | Entidad existente; sin duplicado. | `ExecuteAsync(id, dto)` | `RenameAsync(A, id, "Nuevo")`; response mapeado. |
| `ExecuteAsync_NameOfAnotherEntity_ThrowsDuplicateEntityNameException` | `NameExistsAsync(A, nombre, id) → true`. | `ExecuteAsync` | `DuplicateEntityNameException`. |
| `ExecuteAsync_ChecksDuplicateExcludingOwnId` | Cualquiera. | `ExecuteAsync` | `NameExistsAsync` se llamó con `excludeId == id`. |
| `ExecuteAsync_UnknownId_ThrowsKeyNotFoundException` | `GetByIdAsync` lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `ExecuteAsync_NoTenant_ThrowsUnauthorizedAccessException` / `…_InvalidDto_ThrowsValidationException` | Como arriba. | — | Igual que Create. |
 
*Delete<E>Tests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_NotInUse_Deletes` | `IsInUseAsync → false`. | `ExecuteAsync(id)` | `DeleteAsync` 1 vez. |
| `ExecuteAsync_InUse_ThrowsEntityInUseException` | `IsInUseAsync → true`. | `ExecuteAsync` | `EntityInUseException`; `DeleteAsync` `Times.Never`. |
| `ExecuteAsync_UnknownId_ThrowsKeyNotFoundException` | `GetByIdAsync` lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `ExecuteAsync_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException` |
 
*Get<E>ByIdTests y Get<E>sTests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetById_Existing_ReturnsMappedResponse` | Entidad. | `ExecuteAsync(id)` | Response con `IsActive`. |
| `GetById_UnknownId_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `GetAll_ForwardsPagingAndIncludeInactive` | Página 2, tamaño 10, `includeInactive=true`. | `ExecuteAsync` | Repo llamado con `(A, 2, 10, true)`; `PagedResult` mapeado con el total. |
| `GetAll_InvalidPaging_ThrowsValidationException` | `[Theory]`: página 0, tamaño 0, tamaño 101. | `ExecuteAsync` | `ValidationException` |
| `GetAll_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException` |
 
*Activate<E>Tests / Deactivate<E>Tests*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_Existing_CallsSetActiveWithTrue` (y `…False` en Deactivate) | Entidad. | `ExecuteAsync(id)` | `SetActiveAsync(A, id, true/false)` 1 vez; response con el `IsActive` nuevo. |
| `ExecuteAsync_UnknownId_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `ExecuteAsync_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException`; repo sin llamadas. |
 
*Mapping y validadores:* una prueba `<E>Mapping` dentro de `MappingConfigurationTests` (`AssertConfigurationIsValid`) y, si querés, un test por validador con los límites exactos (`Max` pasa, `Max+1` falla).
 
#### 🧪 Tests del molde — Api (`<E>sControllerTests`)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Endpoints_WithoutToken_Returns401` | Sin token. | `GET /` | 401 |
| `Endpoints_WithEmployeeToken_Returns403` | Cliente Employee. | `GET /` | 403 |
| `GetAll_WithRecruiterToken_Returns200` | Cliente Recruiter. | `GET /` y `GET /{id}` | 200 |
| `Write_WithRecruiterToken_Returns403` | Cliente Recruiter. | `POST`, `PUT`, `DELETE`, `PATCH activate/deactivate` | 403 en todos |
| `Create_WithAdminToken_Returns201WithLocation` | Admin. | `POST` válido | 201, `Location`, body con `isActive:true`. |
| `Update_WithAdminToken_Returns200` | Entidad sembrada. | `PUT` | 200 con el cambio. |
| `Delete_WithAdminToken_Returns204` | Entidad sin uso. | `DELETE` | 204 |
| `Create_DuplicateName_Returns409` | Nombre ya existente (con otro case). | `POST` | 409 |
| `Delete_InUse_Returns409` | Sólo aplica cuando REC-08 exista (se agrega ahí). | `DELETE` | 409 |
| `Create_OrUpdate_InvalidBody_Returns400WithErrors` | Nombre vacío. | `POST` y `PUT` | 400 con `errors`. |
| `GetById_UnknownOrOtherTenant_Returns404` | `[Theory]`. | `GET /{id}` | 404 |
| `GetAll_ReturnsPagedResultWithTotal` | Varias filas. | `GET ?pageNumber=&pageSize=` | 200 con paginación y total. |
| `Deactivate_Then_Activate_AsAdmin_Returns200` | Entidad activa. | `PATCH deactivate` y `activate` | 200 con `isActive` actualizado. |
| `ActivateOrDeactivate_AsRecruiter_Returns403` | Recruiter. | `PATCH` | 403 |
| `GetAll_AsAdmin_IncludeInactiveTrue_ReturnsInactive` | 1 activa + 1 inactiva. | `GET ?includeInactive=true` | Trae ambas. |
| `GetAll_AsRecruiter_IncludeInactiveIsIgnored_AndGetByIdOfInactiveIs404` | Ídem. | `GET ?includeInactive=true` y `GET /{idInactiva}` | Sólo la activa; 404 en la inactiva. |
 
#### 🛠️ Funciones del molde (resumen; el detalle ya lo tenés en `Area`)
- **Create:** validar → tenant → `Trim` del nombre → `NameExistsAsync(tenant, nombre, null)` ⇒ duplicado → `CreateAsync(new <E>(tenant, nombre))` → mapear.
- **Update:** validar → tenant → `GetByIdAsync` (404) → `Trim` → `NameExistsAsync(tenant, nombre, id)` ⇒ duplicado → `RenameAsync` → mapear.
- **Delete:** tenant → `GetByIdAsync` → `IsInUseAsync` ⇒ `EntityInUseException` → `DeleteAsync`.
- **GetById / GetAll / Activate / Deactivate:** como en `Area`.
- **Controller:** lectura `RequireRecruiter`, escritura y `PATCH` `RequireTenantAdmin`. `includeInactive` y la visibilidad de inactivos por id son sólo para Admin: si el usuario no es Admin, forzás `IncludeInactive=false` y el `GET` de un inactivo da 404.
 
**Siempre al cerrar un catálogo:** DbSet en `ApplicationDbContext`, `AddScoped` de los 7 casos de uso en `Recruitment/DependencyInjection.cs`, `AddScoped<I<E>Repository, <E>Repository>` en `Infrastructure/DependencyInjection.cs`, migración `dotnet ef migrations add Add<E>Entity --project MateHR.Infrastructure --startup-project MateHR.Api` y `dotnet ef database update` (D-10 revisada), `MappingConfigurationTests` en verde.
 
---
 
### REC-03 · Subáreas (`SubArea`) — **primera con lógica propia**
 
**Historia de usuario (épica):** Como admin de tenant quiero crear subáreas dentro de un área (Backend dentro de Tecnología) para afinar la búsqueda de un job.
 
**Depende de:** REC-02 (`Area`, hecho).
 
**Qué cambia respecto del molde (y por qué):**
1. Tiene `AreaId` y se puede **mover** de área (`MoveToArea`).
2. El nombre es único **dentro del área**, no del tenant (H-10): "Backend" puede existir en Tecnología y en Datos. Por eso **no** usás el `NameExistsAsync` heredado, sino uno propio (`NameExistsInAreaAsync`).
3. Hay que validar que el área exista, sea del tenant y esté activa. Eso lo hace **Application** (no el repositorio).
4. **Borrar un Area con subáreas tiene que dar 409** (H-09): `AreaRepository.IsInUseAsync` pasa a mirar las subáreas.
5. `NameMaxLength = 100`.
 
#### REC-03.1 — Domain + tests
 
📁 **Creá estos archivos** (carpetas completas):
- `MateHR.Domain/Recruitment/Entities/SubArea.cs`
- `Tests/Domain/Recruitment/Entities/SubAreaTests.cs`
 
🧪 **Tests:** todos los del molde de Domain, **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_ValidData_SetsAreaId` | Tenant, `areaId`, nombre. | Construir | `AreaId` correcto. |
| `Constructor_EmptyAreaId_ThrowsArgumentException` | `Guid.Empty` como área. | Construir | `ArgumentException` (`areaId`). |
| `MoveToArea_ValidId_ChangesArea` | SubArea con área X; otro id Y. | `MoveToArea(Y)` | `AreaId == Y` |
| `MoveToArea_EmptyGuid_ThrowsAndKeepsArea` | Idem; `Guid.Empty`. | `MoveToArea` | `ArgumentException`; el `AreaId` anterior se conserva. |
| `MoveToArea_SameArea_IsIdempotent` | SubArea con área X. | `MoveToArea(X)` | No lanza. |
 
🛠️ **Función:** la entidad implementa `ICatalogEntity` (mismo cuerpo que `Area`), el constructor recibe `(tenantId, areaId, name)` y valida ambos ids con `RecruitmentGuard.NotEmptyGuid`; `MoveToArea` valida el id y asigna.
 
#### REC-03.2 — Infrastructure + tests
 
📁 **Creá:**
- `MateHR.Domain/Recruitment/Interfaces/ISubAreaRepository.cs` → hereda `ICatalogRepository<SubArea>` y suma:
  - `GetAllByAreaAsync(tenantId, areaId, pageNumber, pageSize, includeInactive, ct)`
  - `NameExistsInAreaAsync(tenantId, areaId, name, excludeId, ct)`
  - `UpdateAsync(tenantId, id, name, areaId, ct)` (renombra y mueve en una sola operación)
- `MateHR.Infrastructure/Persistance/Repositories/Recruitment/SubAreaRepository.cs`
- `MateHR.Infrastructure/Persistance/Configurations/Recruitment/SubAreaConfiguration.cs` → tabla `SubAreas`, clave `Id` sin generación, nombre máximo `SubArea.NameMaxLength` requerido, `IsActive` requerido, FK `AreaId → Areas` con `DeleteBehavior.Restrict`, índice `(TenantId, AreaId, Name)`.
- `DbSet<SubArea> SubAreas` en `ApplicationDbContext`.
- Tocás `AreaRepository.cs`: `IsInUseAsync` (override) devuelve `true` si hay alguna `SubArea` con ese `AreaId` en el tenant (activa **o inactiva**).
- Migración `AddSubAreaEntity`.
- Tests: `Tests/Infrastructure/Recruitment/Repositories/SubAreaRepositoryTests.cs`; extendés `AreaRepositoryTests.cs`.
 
🧪 **Tests:** los del molde de Infra (menos `NameExistsAsync`, que no vas a usar) **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAllByAreaAsync_ReturnsOnlySubAreasOfThatArea` | Área X con 2 subáreas, área Y con 1, mismo tenant. | `GetAllByAreaAsync(A, X, 1, 10, false)` | 2 items, total 2. |
| `GetAllByAreaAsync_OtherTenantArea_ReturnsEmpty` | Subáreas en tenant B. | Consultar con tenant A y el área de B | 0 items. |
| `GetAllByAreaAsync_ExcludesInactiveByDefault` | 1 activa + 1 inactiva en X. | `includeInactive=false` y luego `true` | 1 item y luego 2. |
| `NameExistsInAreaAsync_SameNameSameArea_ReturnsTrue` | "Backend" en X. | `NameExistsInAreaAsync(A, X, "Backend", null)` | `true` |
| `NameExistsInAreaAsync_SameNameOtherArea_ReturnsFalse` | "Backend" en X. | Consultar en Y | `false` |
| `NameExistsInAreaAsync_DifferentCaseAndSpaces_ReturnsTrue` | "Backend" en X. | `"  BACKEND "` | `true` |
| `NameExistsInAreaAsync_ExcludingOwnId_ReturnsFalse` | "Backend" con id S. | Excluyendo S | `false` |
| `NameExistsInAreaAsync_InactiveSubArea_ReturnsTrue` | "Backend" inactiva. | Consultar | `true` |
| `NameExistsInAreaAsync_OtherTenant_ReturnsFalse` | "Backend" en tenant B. | Consultar en A | `false` |
| `UpdateAsync_ChangesNameAndArea` | SubArea en X. | `UpdateAsync(A, id, "  Nuevo ", Y)` | Persistido como "Nuevo" en Y. |
| `UpdateAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `UpdateAsync` | `KeyNotFoundException` |
| `AreaRepository_IsInUseAsync_AreaWithSubAreas_ReturnsTrue` | Área con 1 subárea. | `IsInUseAsync(A, areaId)` | `true` |
| `AreaRepository_IsInUseAsync_AreaWithOnlyInactiveSubAreas_ReturnsTrue` | Subárea inactiva. | Idem | `true` |
| `AreaRepository_IsInUseAsync_AreaWithoutSubAreas_ReturnsFalse` | Área sola. | Idem | `false` |
| `AreaRepository_IsInUseAsync_SubAreasOfOtherTenant_ReturnsFalse` | Subárea con ese `AreaId` pero otro tenant (dato inconsistente a propósito). | Idem | `false` |
 
🛠️ **Funciones:**
- `GetAllByAreaAsync`: igual que `GetAllAsync` del molde pero filtrando también por `AreaId`.
- `NameExistsInAreaAsync`: normalizar el nombre (`Trim().ToLowerInvariant()`), comparar `Name.ToLower()` dentro de `(tenantId, areaId)`, excluir `excludeId` si viene. **No** filtra por `IsActive`.
- `UpdateAsync`: cargar la entidad (con tracking, filtrando por tenant), `Rename` + `MoveToArea`, `SaveChanges`. Si no existe → `KeyNotFoundException`.
- `AreaRepository.IsInUseAsync`: `AnyAsync` sobre `SubAreas` con `TenantId` y `AreaId`.
 
**Trampa:** InMemory no valida la FK ni el índice. La unicidad dentro del área se prueba en Application.
 
#### REC-03.3 — Application + tests
 
📁 **Creá en `MateHR.Application/Recruitment/SubAreas/`:**
- `DTOs/`: `CreateSubAreaDto` (`AreaId`, `Name`), `UpdateSubAreaDto` (`AreaId`, `Name`), `GetSubAreasRequest` (`AreaId?`, `PageNumber=1`, `PageSize=20`, `IncludeInactive=false`), `SubAreaResponse` (`Id`, `AreaId`, `Name`, `IsActive`).
- `Validators/`: `CreateSubAreaDtoValidator` (AreaId no vacío, nombre no vacío y ≤ `SubArea.NameMaxLength`), `UpdateSubAreaDtoValidator`, `GetSubAreasRequestValidator` (página ≥ 1, tamaño 1–100).
- `Interfaces/`: 7 (`ICreateSubArea`, …).
- `Commands/`: `CreateSubArea`, `UpdateSubArea`, `DeleteSubArea`, `ActivateSubArea`, `DeactivateSubArea`.
- `Queries/`: `GetSubAreaById`, `GetSubAreas`.
- `Mappings/SubAreaMapping.cs`; registro en `Recruitment/DependencyInjection.cs`.
- Tests en `Tests/Application/Recruitment/SubAreas/` (`Commands/…Tests.cs`, `Queries/…Tests.cs`).
 
🧪 **Tests:** el molde de Application **más** estos (mockeá `IAreaRepository`, `ISubAreaRepository`, `ITenantContext`):
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Create_ValidDto_ChecksAreaAndCreatesSubArea` | Área activa existente (`GetByIdAsync` la devuelve); `NameExistsInAreaAsync → false`. | `ExecuteAsync` | `CreateAsync` con el `AreaId` y nombre trimmeado; response con `AreaId`. |
| `Create_UnknownArea_ThrowsKeyNotFoundException` | `IAreaRepository.GetByIdAsync` lanza. | `ExecuteAsync` | `KeyNotFoundException`; `CreateAsync` `Times.Never`. |
| `Create_AreaOfOtherTenant_ThrowsKeyNotFoundException` | Idem (el repo filtra por tenant y lanza). | `ExecuteAsync` | `KeyNotFoundException` |
| `Create_InactiveArea_ThrowsValidationException` | Área con `IsActive=false`. | `ExecuteAsync` | `ValidationException`; no crea. |
| `Create_DuplicateNameInSameArea_ThrowsDuplicateEntityNameException` | `NameExistsInAreaAsync → true`. | `ExecuteAsync` | `DuplicateEntityNameException` |
| `Create_SameNameInOtherArea_Succeeds` | `NameExistsInAreaAsync(…, areaDistinta) → false`. | `ExecuteAsync` | Crea. |
| `Update_MovesToExistingActiveArea_CallsUpdateAsync` | SubArea en X; DTO con área Y activa. | `ExecuteAsync(id, dto)` | `UpdateAsync(A, id, nombre, Y)`. |
| `Update_NewAreaUnknown_ThrowsKeyNotFoundException` | `GetByIdAsync(Y)` lanza. | `ExecuteAsync` | `KeyNotFoundException`; no persiste. |
| `Update_NameDuplicatedInTargetArea_ThrowsDuplicateEntityNameException` | `NameExistsInAreaAsync(A, Y, nombre, id) → true`. | `ExecuteAsync` | `DuplicateEntityNameException` |
| `Update_ChecksDuplicateExcludingOwnId` | Cualquiera. | `ExecuteAsync` | `excludeId == id` |
| `Delete_InUse_ThrowsEntityInUseException` | `IsInUseAsync → true` (lo usa un job desde REC-08). | `ExecuteAsync` | `EntityInUseException` |
| `GetAll_WithAreaId_UsesGetAllByAreaAsync` | Request con `AreaId`. | `ExecuteAsync` | Se llamó `GetAllByAreaAsync`, **no** `GetAllAsync`. |
| `GetAll_WithoutAreaId_UsesGetAllAsync` | Request sin `AreaId`. | `ExecuteAsync` | Se llamó `GetAllAsync`. |
 
🛠️ **Funciones:**
- **`CreateSubArea`:** validar → tenant → `IAreaRepository.GetByIdAsync(tenant, areaId)` (404 si no existe o es de otro tenant) → si el área está inactiva, `ValidationException` con un mensaje claro → `NameExistsInAreaAsync(tenant, areaId, nombreTrim, null)` ⇒ duplicado → `CreateAsync(new SubArea(tenant, areaId, nombre))` → mapear.
- **`UpdateSubArea`:** validar → tenant → `GetByIdAsync` (404) → traer el área destino (404 / inactiva) → `NameExistsInAreaAsync(tenant, areaDestino, nombreTrim, id)` → `UpdateAsync` → mapear.
- **`GetSubAreas`:** si hay `AreaId` → `GetAllByAreaAsync`; si no → `GetAllAsync`.
- El resto, como el molde.
 
#### REC-03.4 — Api + tests
 
📁 `MateHR.Api/Controllers/v1/Recruitment/SubAreasController.cs` (ruta `api/v1/recruitment/sub-areas`) y `Tests/Api/Controllers/v1/Recruitment/SubAreasControllerTests.cs`. Mismas policies que el molde; el `GET` lista acepta `?areaId=`.
 
🧪 **Tests:** molde de Api (en `Create` sembrás antes un `Area` con `SeedArea`) **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetAll_FilteredByAreaId_ReturnsOnlyThatArea` | Subáreas en dos áreas. | `GET ?areaId=X` | Sólo las de X. |
| `Create_UnknownArea_Returns404` | Admin; `areaId` inexistente. | `POST` | 404 |
| `Create_InactiveArea_Returns400` | Área desactivada. | `POST` | 400 |
| `Create_DuplicateInSameArea_Returns409` / `Create_SameNameOtherArea_Returns201` | Dos áreas; "Backend" ya en X. | `POST` en X / en Y | 409 / 201 |
| `Update_MoveToAnotherArea_Returns200WithNewAreaId` | SubArea en X. | `PUT` con área Y | 200 con `areaId == Y` |
| `Delete_Area_WithSubAreas_Returns409` | Área con subárea. | `DELETE /areas/{id}` (controller de Areas) | 409 (H-09) |
 
**Listo cuando (REC-03)**
- [ ] Los 4 subtickets en verde, migración `AddSubAreaEntity` aplicada, DI registrada.
- [ ] Borrar un Area con subáreas da 409 (no 500).
- [ ] `SubAreaMapping` válido.
 
---
 
### REC-04 · Clientes (`Client`)
 
**Historia de usuario (épica):** Como admin de tenant quiero mantener mis clientes (internos o externos) para asociarlos a los jobs.
 
**Depende de:** nada (molde puro). **Lo usa:** `Job.ClientId` (D-13).
 
**Qué cambia respecto del molde:** `NameMaxLength = 150`; campo `ClientType` (`Internal`/`External`, enum que ya existe); `Update(name, clientType)` cambia las dos cosas.
 
**REC-04.1 — Domain** · 📁 `Client.cs`, `ClientTests.cs`. Tests: molde **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_ValidClientType_SetsIt` | `ClientType.External`. | Construir | `ClientType == External` |
| `Constructor_UndefinedClientType_ThrowsArgumentOutOfRangeException` | `(ClientType)99` y `(ClientType)0`. | Construir | `ArgumentOutOfRangeException` |
| `Update_ValidData_ChangesNameAndType` | Cliente Internal; `"  Nuevo "`, External. | `Update` | Nombre "Nuevo", tipo External. |
| `Update_UndefinedType_ThrowsAndKeepsValues` | Cliente existente; tipo inválido. | `Update` | `ArgumentOutOfRangeException`; nombre y tipo anteriores intactos. |
| `Update_BlankName_ThrowsAndKeepsValues` | Idem; nombre vacío. | `Update` | `ArgumentException`; nada cambió. |
 
> 🛠️ Ojo con el mismo defecto de H-03: en `Update`, **validá las dos cosas antes de asignar** ninguna.
 
**REC-04.2 — Infrastructure** · 📁 `IClientRepository` (hereda `ICatalogRepository<Client>` + `UpdateAsync(tenantId, id, name, clientType)`), `ClientRepository`, `ClientConfiguration` (`ClientType` con `HasConversion<int>()`, requerido), `DbSet<Client> Clients`, migración `AddClientEntity`, `ClientRepositoryTests`. Tests: molde **más** `CreateAsync_PersistsClientType`, `UpdateAsync_ChangesNameAndType`, `UpdateAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException`, `GetAllAsync_ReturnsClientType`.
 
**REC-04.3 — Application** · 📁 `MateHR.Application/Recruitment/Clients/…`. DTOs `CreateClientDto(Name, ClientType?)` y `UpdateClientDto` con `ClientType` **nullable** (para detectar "no vino"). Validador: nombre ≤ 150 y `ClientType` no nulo y definido (`IsInEnum`). Tests: molde **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Create_ValidDto_PassesClientTypeToEntity` | DTO con `External`. | `ExecuteAsync` | `CreateAsync` recibió un `Client` con `External`; response con el tipo. |
| `Create_MissingOrUndefinedClientType_ThrowsValidationException` | `[Theory]`: `null`, `(ClientType)99`. | `ExecuteAsync` | `ValidationException`; repo sin llamadas. |
| `Update_ChangesTypeAndName_CallsUpdateAsync` | Cliente existente. | `ExecuteAsync` | `UpdateAsync(A, id, nombreTrim, tipo)`. |
 
**REC-04.4 — Api** · 📁 `ClientsController` (`/api/v1/recruitment/clients`) y tests. `clientType` viaja como **texto** (`"Internal"`/`"External"`): verificá que el serializador JSON del proyecto tenga el `JsonStringEnumConverter`; si no, agregalo en `Program.cs` (y que lo cubra un test). Tests: molde **más** `Create_WithClientTypeAsText_Returns201AndEchoesType`, `Create_InvalidClientTypeText_Returns400`, `Update_ChangeType_Returns200`.
 
**Listo cuando:** [ ] 4 subtickets en verde; [ ] migración `AddClientEntity`; [ ] `Create_DuplicateName_Returns409` y el resto del molde.
 
---
 
### REC-05 · Pasos de proceso (`ProcessStep`) y REC-06 · Motivos de búsqueda (`SearchReason`)
 
Clones **puros** del molde. Sólo cambian el nombre y el largo.
 
| Ticket | Entidad | `NameMaxLength` | Ruta | Archivos (cambian sólo el nombre) |
|---|---|---|---|---|
| REC-05 | `ProcessStep` (Screening, Entrevista técnica, Oferta…) | 100 | `/api/v1/recruitment/process-steps` | `ProcessStep.cs`, `IProcessStepRepository`, `ProcessStepRepository`, `ProcessStepConfiguration`, `ProcessStepMapping`, `ProcessStepsController`, carpeta `Application/Recruitment/ProcessSteps/` |
| REC-06 | `SearchReason` (Reemplazo, Aumento de equipo…) | 150 | `/api/v1/recruitment/search-reasons` | `SearchReason.cs`, `ISearchReasonRepository`, `SearchReasonRepository`, `SearchReasonConfiguration`, `SearchReasonMapping`, `SearchReasonsController`, carpeta `Application/Recruitment/SearchReasons/` |
 
Para cada uno hacés **los 4 subtickets** (.1 Domain, .2 Infra con migración `AddProcessStepEntity` / `AddSearchReasonEntity`, .3 Application, .4 Api) usando **todos los tests del molde**. No hay tests extra.
 
**Listo cuando (cada uno):** [ ] 4 capas en verde; [ ] DbSet + DI + migración; [ ] mapping válido.
 
> 💡 Es el momento de cronometrarte: si el primer clon te llevó medio día, el segundo debería llevarte menos de la mitad. Si no, revisemos qué te frena.
 
---
 
### REC-07 · Estados de proceso de candidato (`CandidateProcessStatus`) — con "estado inicial"
 
**Historia de usuario (épica):** Como admin de tenant quiero catalogar los estados de un proceso de selección (Postulado, En entrevista, Oferta, Contratado, Rechazado) y marcar **uno como inicial**; el recruiter los ve y los usa.
 
**Depende de:** REC-00.6 (`InitialStatusProtectedException`). **Lo usan:** REC-10 y REC-11.
 
**Qué cambia respecto del molde (D-02):**
- `NameMaxLength = 100`.
- Campo `IsInitial`. **Hay uno solo por tenant.** El inicial es el estado que se asigna cuando alguien se postula.
- No se puede **desactivar ni borrar** el estado inicial (`InitialStatusProtectedException` → 409). Para cambiar de inicial: marcás otro y recién ahí el viejo se puede desactivar.
- Marcar uno como inicial **desmarca** al anterior en la misma operación.
 
**REC-07.1 — Domain** · 📁 `CandidateProcessStatus.cs`, `CandidateProcessStatusTests.cs`. Tests: molde **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_Default_IsNotInitial` | Estado nuevo. | Leer `IsInitial` | `false` |
| `Constructor_WithIsInitialTrue_IsInitial` | Param `isInitial: true`. | Construir | `IsInitial == true` |
| `MarkAsInitial_NotInitial_BecomesInitial` | Estado no inicial. | `MarkAsInitial()` | `IsInitial == true` |
| `UnmarkAsInitial_Initial_BecomesNotInitial` | Estado inicial. | `UnmarkAsInitial()` | `IsInitial == false` |
| `MarkAsInitial_AlreadyInitial_IsIdempotent` | Estado inicial. | `MarkAsInitial()` otra vez | No lanza. |
 
**REC-07.2 — Infrastructure** · 📁 `ICandidateProcessStatusRepository` (hereda el molde + `GetInitialAsync(tenantId)` que devuelve `null` si no hay + `SetInitialAsync(tenantId, id)`), `CandidateProcessStatusRepository`, `CandidateProcessStatusConfiguration` (`IsInitial` requerido, índice `(TenantId, IsInitial)`), DbSet, migración `AddCandidateProcessStatusEntity`. Tests: molde **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetInitialAsync_WithInitial_ReturnsIt` | Estado inicial en A. | `GetInitialAsync(A)` | Ese estado. |
| `GetInitialAsync_WithoutInitial_ReturnsNull` | Estados no iniciales. | `GetInitialAsync(A)` | `null` |
| `GetInitialAsync_InitialOnlyInOtherTenant_ReturnsNull` | Inicial en B. | `GetInitialAsync(A)` | `null` |
| `SetInitialAsync_UnmarksPreviousAndMarksNew` | A inicial, B no. | `SetInitialAsync(A, idB)` | B inicial, A no; **un solo** inicial en el tenant. |
| `SetInitialAsync_NoPreviousInitial_MarksIt` | Ninguno inicial. | `SetInitialAsync` | Queda inicial. |
| `SetInitialAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `SetInitialAsync` | `KeyNotFoundException`; no se desmarcó nada. |
| `SetInitialAsync_DoesNotTouchOtherTenants` | Inicial en B y en A. | `SetInitialAsync(A, …)` | El de B sigue inicial. |
 
🛠️ `SetInitialAsync`: cargar con tracking los estados del tenant que sean iniciales o el objetivo, desmarcar los demás, marcar el objetivo y guardar **en un solo `SaveChanges`** (así es atómico).
 
**REC-07.3 — Application** · 📁 `Application/Recruitment/CandidateProcessStatuses/…` + un caso de uso extra `SetInitialCandidateProcessStatus` (+ `ISetInitial…`). `CreateCandidateProcessStatusDto` con `IsInitial` opcional (default `false`). Tests: molde **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Create_WithIsInitialTrue_CallsSetInitialAfterCreate` | DTO `IsInitial=true`. | `ExecuteAsync` | Se creó y se llamó `SetInitialAsync` (así queda un solo inicial). |
| `SetInitial_ExistingActiveStatus_CallsRepoAndReturnsInitial` | Estado activo. | `ExecuteAsync(id)` | `SetInitialAsync(A, id)` 1 vez; response con `IsInitial=true`. |
| `SetInitial_InactiveStatus_ThrowsValidationException` | Estado inactivo. | `ExecuteAsync` | `ValidationException` (un inicial inactivo rompería el apply). |
| `SetInitial_UnknownId_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `Deactivate_InitialStatus_ThrowsInitialStatusProtectedException` | Estado con `IsInitial=true`. | `ExecuteAsync` | `InitialStatusProtectedException`; `SetActiveAsync` `Times.Never`. |
| `Deactivate_NonInitialStatus_Works` | Estado común. | `ExecuteAsync` | Desactiva. |
| `Delete_InitialStatus_ThrowsInitialStatusProtectedException` | Estado inicial. | `ExecuteAsync` | `InitialStatusProtectedException`; `DeleteAsync` `Times.Never`. |
| `Delete_InUse_ThrowsEntityInUseException` | `IsInUseAsync → true`. | `ExecuteAsync` | `EntityInUseException` |
| `Response_IncludesIsInitial` | Estado inicial. | `GetById` | `IsInitial == true` |
 
**REC-07.4 — Api** · 📁 `CandidateProcessStatusesController` (`/api/v1/recruitment/candidate-process-statuses`) + endpoint `PATCH /{id}/set-initial` (Admin). Tests: molde **más**:
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `SetInitial_AsAdmin_Returns200AndOthersAreNotInitial` | Dos estados, uno inicial. | `PATCH /{idOtro}/set-initial` y `GET` | 200; el listado muestra un único inicial. |
| `SetInitial_AsRecruiter_Returns403` | Recruiter. | `PATCH` | 403 |
| `Deactivate_Initial_Returns409` | Estado inicial. | `PATCH deactivate` | 409 |
| `Delete_Initial_Returns409` | Estado inicial. | `DELETE` | 409 |
| `SetInitial_UnknownId_Returns404` | Admin. | `PATCH` | 404 |
 
**Listo cuando (REC-07):** [ ] 4 subtickets en verde; [ ] migración aplicada; [ ] no se puede dejar al tenant sin inicial por desactivar o borrar.
 
---
 
## BLOQUE 6 — REC-12 · Catálogos por defecto
 
### REC-12 · Catálogos por defecto al crear un tenant (H-12)
 
**Historia de usuario (épica):** Como admin de un tenant recién creado quiero encontrar listos los catálogos básicos (estados de job, estados de proceso con un inicial, pasos y motivos), para empezar a cargar jobs sin configurar todo a mano — y para que el apply del portal público funcione desde el primer día.
 
**Depende de:** REC-05, REC-06, REC-07 y los catálogos de JobStatus (hecho). **Nota:** recién se vuelve imprescindible en REC-11.
 
**Valores por defecto (propuestos):**
- `JobStatus`: Abierto, En pausa, Cerrado.
- `CandidateProcessStatus`: **Postulado (inicial)**, En entrevista, Oferta, Contratado, Rechazado.
- `ProcessStep`: Screening, Entrevista técnica, Entrevista final, Oferta.
- `SearchReason`: Reemplazo, Aumento de equipo, Proyecto nuevo.
 
#### REC-12.1 — Application + tests (no hay Domain ni Infra nuevos)
 
📁 **Creá:**
- `MateHR.Application/Recruitment/Interfaces/IRecruitmentDefaultsSeeder.cs` → `Task<RecruitmentDefaultsResult> SeedAsync(Guid tenantId, CancellationToken ct)`.
- `MateHR.Application/Recruitment/Services/RecruitmentDefaultsSeeder.cs`.
- `MateHR.Application/Recruitment/DTOs/RecruitmentDefaultsResult.cs` (cantidad creada por catálogo).
- Registro en `Recruitment/DependencyInjection.cs`.
- `Tests/Application/Recruitment/Services/RecruitmentDefaultsSeederTests.cs`.
 
🧪 **Tests** (repos de los 4 catálogos mockeados)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `SeedAsync_EmptyTenant_CreatesAllDefaults` | Los `NameExistsAsync` devuelven `false`. | `SeedAsync(A)` | Se crearon 3 JobStatus, 5 estados de proceso, 4 pasos y 3 motivos, todos con tenant A. |
| `SeedAsync_CreatesExactlyOneInitialStatus_Postulado` | Idem. | `SeedAsync` | El estado "Postulado" se creó como inicial y los otros no. |
| `SeedAsync_ExistingNames_AreSkipped` | `NameExistsAsync("Abierto") → true`, el resto `false`. | `SeedAsync` | "Abierto" no se crea; el resultado informa cuántos se crearon. |
| `SeedAsync_Twice_IsIdempotent` | Segunda corrida con todo existente. | `SeedAsync` | Cero creaciones; no lanza. |
| `SeedAsync_TenantAlreadyHasInitialStatus_DoesNotCreateAnotherInitial` | `GetInitialAsync → algo`. | `SeedAsync` | "Postulado" se crea (si no existe) **sin** marcarse inicial. |
| `SeedAsync_EmptyTenantId_ThrowsArgumentException` | `Guid.Empty`. | `SeedAsync` | `ArgumentException`; repos sin llamadas. |
 
🛠️ **Función:** para cada catálogo, recorrer los nombres por defecto; si `NameExistsAsync` da `false`, crear. Para el estado inicial: sólo marcar inicial si el tenant no tenía ninguno. Devolver las cuentas.
 
#### REC-12.2 — Hook en `CreateTenant` + tests
 
📁 Tocás `MateHR.Application/Tenants/Commands/CreateTenant.cs` (inyecta `IRecruitmentDefaultsSeeder`) y `Tests/Application/Tenants/Commands/CreateTenantTests.cs` (sólo agregás tests; al constructor le pasás un mock más).
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ValidTenant_SeedsRecruitmentDefaults` | DTO válido. | `ExecuteAsync` | `SeedAsync(tenantCreado.Id)` 1 vez. |
| `ExecuteAsync_SeederThrows_TenantStillCreatedAndNoException` | Seeder lanza. | `ExecuteAsync` | No lanza; devuelve el tenant; el error se logueó (usá un `ILogger` mock y verificá que se llamó). |
| `ExecuteAsync_InvalidDto_DoesNotSeed` | DTO inválido. | `ExecuteAsync` | `ValidationException`; seeder `Times.Never`. |
 
> Decisión: si el seed falla, **no** se cae la creación del tenant (se puede reintentar con REC-12.3).
 
#### REC-12.3 — Api + tests
 
📁 Tocás `MateHR.Api/Controllers/v1/TenantsController.cs` → `POST /api/v1/tenants/{id}/recruitment-defaults` (SuperAdmin). Tests en `TenantsControllerTests.cs`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `SeedDefaults_AsSuperAdmin_Returns200WithCounts` | Tenant sembrado sin catálogos. | `POST /{id}/recruitment-defaults` | 200 con cantidades creadas. |
| `SeedDefaults_Twice_SecondCreatesNothing` | Idem. | `POST` dos veces | La segunda con cantidades en 0. |
| `SeedDefaults_UnknownTenant_Returns404` | Id inexistente. | `POST` | 404 |
| `SeedDefaults_AsAdminOrWithoutToken_Returns403Or401` | Cliente Admin / sin token. | `POST` | 403 / 401 |
| `CreateTenant_ThenListJobStatuses_AsTenantAdmin_ShowsDefaults` | Crear tenant y un Admin para él. | `GET /recruitment/job-statuses` | Aparecen Abierto, En pausa, Cerrado. |
 
**Listo cuando (REC-12):** [ ] 3 subtickets en verde; [ ] un tenant nuevo tiene un único estado inicial.
 
 
---
 
## BLOQUE 7 — REC-08 · Job (el ticket más grande)
 
**Historia de usuario (épica):** Como recruiter/admin quiero crear un job con sus datos, cliente, área/subárea, seniority, rango salarial, motivo, descripción pública, observaciones internas y pasos ordenados; consultarlo y filtrarlo; cambiarle estado, datos y notas; cerrarlo; y gestionar su borrado (el recruiter **solicita**, el admin **confirma o cancela**).
 
**Depende de:** REC-00.5, REC-00.6, REC-02 a REC-07 (todos los catálogos).
 
**Cambios respecto del backlog viejo (todos explicados en la Parte B):**
- `ClientId` en vez de `ClientType + ClientName` (D-13).
- `Description` pública además de `Observations` interna (D-15).
- "Cerrado" = `CloseDate != null`; `IsActive=false` sólo por borrado confirmado; un job borrado es invisible (404) (D-14).
- Un job cerrado no se edita (`JobAlreadyClosedException`).
- Nuevo caso de uso `CancelJobDeletion` (H-07).
- Nombre único entre los jobs **abiertos del mismo cliente** (D-18).
- `SetJobSteps` lo puede hacer el Recruiter (antes sólo Admin; no tenía sentido que pudiera crear el job con pasos pero no editarlos).
- Referenciar un catálogo **inactivo** → `ValidationException`; inexistente/de otro tenant → `KeyNotFoundException` (D-19).
 
### REC-08.1 — Domain + tests
 
📁 **Creá estos archivos** (carpetas completas, primera entidad "grande"):
- `MateHR.Domain/Recruitment/Entities/Job.cs`
- `MateHR.Domain/Recruitment/Entities/JobStep.cs`
- `Tests/Domain/Recruitment/Entities/JobTests.cs`
- `Tests/Domain/Recruitment/Entities/JobStepTests.cs`
 
**Cómo es `Job` (propiedades, todas `private set`, constructor privado vacío para EF):**
`Id`, `TenantId`, `Name` (≤150), `Description` (≤4000, opcional), `Seniority` (enum), `AreaId`, `SubAreaId`, `ClientId`, `SalaryMin`, `SalaryMax` (enteros ≥ 0, ARS), `JobStatusId`, `SearchReasonId`, `Observations` (≤4000, opcional), `IsActive`, `OpenDate`, `CloseDate?`, `DeletionRequestedAt?`, `DeletionRequestedBy?`, `DeletionConfirmedAt?`, `UpdatedAt?` y la lista de `Steps` (de sólo lectura hacia afuera). Propiedades calculadas: `IsClosed` (`CloseDate` tiene valor) e `IsOpen` (`IsActive && !IsClosed`).
 
**Cómo es `JobStep`:** `Id`, `JobId`, `ProcessStepId`, `Order` (≥ 1). Constructor valida ids no vacíos y orden ≥ 1.
 
**Operaciones de `Job`:** constructor; `UpdateData(...)`; `ChangeStatus(jobStatusId)`; `UpdateObservations(texto)`; `SetSteps(idsEnOrden)`; `RequestDeletion(userId, moment)`; `CancelDeletionRequest()`; `ConfirmDeletion(moment)`; `Close(moment)`.
 
🧪 **Tests — `JobTests`** (helper privado `CreateJob(...)` con parámetros con nombre y defaults válidos, así cada test cambia sólo lo que le importa)
 
*Constructor*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_ValidData_SetsDefaults` | Datos válidos. | Construir | `Id` no vacío, `IsActive == true`, `OpenDate` ≈ ahora (UTC), `CloseDate == null`, `IsClosed == false`, `IsOpen == true`, sin pedido de borrado, `Steps` vacío, `UpdatedAt == null`. |
| `Constructor_EmptyTenant_ThrowsArgumentException` | `Guid.Empty`. | Construir | `ArgumentException` |
| `Constructor_EmptyAreaSubAreaClientStatusOrReason_ThrowsArgumentException` | `[Theory]` con cada uno de esos 5 ids vacío. | Construir | `ArgumentException` indicando el parámetro. |
| `Constructor_BlankName_ThrowsArgumentException` | `""` y `"  "`. | Construir | `ArgumentException` |
| `Constructor_NameTooLong_ThrowsArgumentException` | `Max+1`. | Construir | `ArgumentException` |
| `Constructor_NameWithSpaces_TrimsName` | `"  Backend Dev  "`. | Construir | `"Backend Dev"` |
| `Constructor_UndefinedSeniority_ThrowsArgumentOutOfRangeException` | `(SeniorityLevel)0` y `99`. | Construir | `ArgumentOutOfRangeException` |
| `Constructor_NegativeSalary_ThrowsArgumentOutOfRangeException` | `salaryMin = -1`; luego `salaryMax = -1`. | Construir | `ArgumentOutOfRangeException` |
| `Constructor_SalaryMaxLessThanMin_ThrowsArgumentException` | min 500, max 100. | Construir | `ArgumentException` (`salaryMax`) |
| `Constructor_SalaryMaxEqualsMin_Works` | min = max = 1000. | Construir | No lanza. |
| `Constructor_DescriptionAndObservationsNull_Works` | `null` en ambos. | Construir | No lanza; quedan `null`. |
| `Constructor_DescriptionOrObservationsTooLong_ThrowsArgumentException` | `Max+1` en cada uno. | Construir | `ArgumentException` |
| `Constructor_ObservationsWithSpaces_TrimsThem` | `"  nota  "`. | Construir | `"nota"` |
 
*Edición*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `UpdateData_ValidData_ChangesAllAndStampsUpdatedAt` | Job abierto. | `UpdateData` con valores **distintos** a los originales | Todo cambió; `UpdatedAt` ≈ ahora. |
| `UpdateData_InvalidData_ThrowsAndKeepsEverything` | `[Theory]`: nombre vacío, seniority inválido, salario max < min, ids vacíos. | `UpdateData` | Excepción adecuada y **ningún** campo cambió (validá todo antes de asignar: H-03). |
| `ChangeStatus_ValidId_ChangesAndStampsUpdatedAt` | Job abierto. | `ChangeStatus(otroId)` | `JobStatusId` nuevo; `UpdatedAt` seteado. |
| `ChangeStatus_EmptyId_ThrowsAndKeepsStatus` | Job. | `ChangeStatus(Guid.Empty)` | `ArgumentException`; sin cambio. |
| `UpdateObservations_Valid_ChangesAndTrims` | Job. | `UpdateObservations("  hola ")` | `"hola"`; `UpdatedAt`. |
| `UpdateObservations_NullOrBlank_ClearsObservations` | Job con nota. | `UpdateObservations(null)` y `"  "` | Queda `null`. |
| `UpdateObservations_TooLong_ThrowsAndKeepsValue` | `Max+1`. | `UpdateObservations` | `ArgumentException`; sin cambio. |
| `UpdateDataChangeStatusObservationsSetSteps_OnClosedJob_ThrowsJobAlreadyClosedException` | Job cerrado (`Close(now)`). | Cada una de las 4 operaciones (`[Theory]`) | `JobAlreadyClosedException`; nada cambió. |
 
*Pasos*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `SetSteps_ThreeIds_CreatesStepsOrderedOneToThree` | 3 ids. | `SetSteps` | 3 `JobStep` con `Order` 1, 2, 3 respetando el orden dado y `JobId == job.Id`. |
| `SetSteps_ReplacesPreviousSteps` | Job con 3 pasos; 2 ids nuevos. | `SetSteps` | Sólo los 2 nuevos, orden 1–2. |
| `SetSteps_EmptyList_ClearsSteps` | Job con pasos. | `SetSteps([])` | `Steps` vacío. |
| `SetSteps_DuplicateId_ThrowsArgumentException` | `[a, b, a]`. | `SetSteps` | `ArgumentException`; los pasos anteriores **se conservan**. |
| `SetSteps_EmptyGuid_ThrowsArgumentException` | `[a, Guid.Empty]`. | `SetSteps` | `ArgumentException`; pasos anteriores intactos. |
| `SetSteps_Null_ThrowsArgumentNullException` | `null`. | `SetSteps` | `ArgumentNullException` |
 
*Borrado en dos pasos*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `RequestDeletion_SetsRequestFieldsAndKeepsJobActive` | Job abierto; `userId`, momento. | `RequestDeletion` | `DeletionRequestedAt/By` seteados; `IsActive` sigue `true`; `DeletionConfirmedAt == null`. |
| `RequestDeletion_EmptyUserId_ThrowsArgumentException` | `Guid.Empty`. | `RequestDeletion` | `ArgumentException` |
| `RequestDeletion_Twice_IsIdempotentAndKeepsFirstRequest` | Pedido ya hecho por el usuario X; segundo pedido del usuario Y. | `RequestDeletion` otra vez | No lanza; siguen los datos del primer pedido. |
| `RequestDeletion_OnClosedJob_Works` | Job cerrado. | `RequestDeletion` | Funciona (se puede pedir borrar un job ya cerrado). |
| `CancelDeletionRequest_WithRequest_ClearsRequestFields` | Pedido hecho. | `CancelDeletionRequest()` | Campos de pedido en `null`; job activo. |
| `CancelDeletionRequest_WithoutRequest_IsNoOp` | Job sin pedido. | `CancelDeletionRequest()` | No lanza. |
| `ConfirmDeletion_WithRequest_SoftDeletes` | Pedido hecho. | `ConfirmDeletion(moment)` | `IsActive == false`, `DeletionConfirmedAt == moment`, `IsOpen == false`. |
| `ConfirmDeletion_WithoutRequest_ThrowsDeletionNotRequestedException` | Job sin pedido. | `ConfirmDeletion` | `DeletionNotRequestedException`; sigue activo. |
| `ConfirmDeletion_Twice_IsIdempotentAndKeepsFirstMoment` | Ya confirmado. | `ConfirmDeletion(otroMomento)` | No lanza; `DeletionConfirmedAt` no cambia. |
 
*Cierre*
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Close_OpenJob_SetsCloseDateAndKeepsIsActive` | Job abierto. | `Close(moment)` | `CloseDate == moment`, `IsClosed == true`, `IsOpen == false`, **`IsActive` sigue `true`** (D-14). |
| `Close_AlreadyClosed_ThrowsJobAlreadyClosedException` | Job cerrado. | `Close` | `JobAlreadyClosedException`; `CloseDate` sin cambio. |
| `Close_MomentBeforeOpenDate_ThrowsArgumentOutOfRangeException` | `moment = OpenDate - 1 día`. | `Close` | `ArgumentOutOfRangeException` |
 
🧪 **Tests — `JobStepTests`**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_ValidData_SetsProperties` | Ids válidos y orden 1. | Construir | Propiedades correctas; `Id` no vacío. |
| `Constructor_EmptyJobIdOrProcessStepId_ThrowsArgumentException` | `[Theory]`. | Construir | `ArgumentException` |
| `Constructor_OrderZeroOrNegative_ThrowsArgumentOutOfRangeException` | `0` y `-1`. | Construir | `ArgumentOutOfRangeException` |
 
🛠️ **Funciones, paso a paso**
- **Constructor:** validar **todo** (ids no vacíos con `RecruitmentGuard.NotEmptyGuid`, nombre con `RequiredName`, enum con `ValidEnum`, salarios ≥ 0 con `NonNegative`, max ≥ min, largo de textos) y recién después asignar. `OpenDate = UtcNow`, `IsActive = true`.
- **`UpdateData`:** primero chequeá `IsClosed` (→ `JobAlreadyClosedException`), después validá **todo** en variables locales, después asignás, `UpdatedAt = UtcNow`.
- **`SetSteps`:** chequeo de cerrado → recibís la lista → ¿null? → ¿hay Guid vacío o repetidos? → recién ahí limpiás la colección y creás los `JobStep` con `Order` 1..n.
- **`RequestDeletion`:** si ya hay un pedido, no hacés nada; si no, seteás fecha y usuario.
- **`CancelDeletionRequest`:** limpiás ambos campos de pedido.
- **`ConfirmDeletion`:** si ya está confirmado, no hacés nada; si no hay pedido → `DeletionNotRequestedException`; si hay, `IsActive=false` y `DeletionConfirmedAt`.
- **`Close`:** si ya está cerrado → `JobAlreadyClosedException`; si el momento es anterior a `OpenDate` → `ArgumentOutOfRangeException`; si no, `CloseDate = moment`.
 
**Trampas**
- La lista interna de pasos es privada y se expone como `IReadOnlyList`. EF necesita acceso por el campo (se configura en Infra).
- Los tests de fecha usan `BeCloseTo`, no igualdad exacta.
 
**Listo cuando:** [ ] todos los tests de `Job` y `JobStep` en verde; [ ] ninguna operación deja el objeto a medio cambiar si falla.
 
---
 
### REC-08.2 — Infrastructure + tests
 
📁 **Creá:**
- `MateHR.Domain/Recruitment/Interfaces/IJobRepository.cs`
- `MateHR.Infrastructure/Persistance/Repositories/Recruitment/JobRepository.cs`
- `MateHR.Infrastructure/Persistance/Configurations/Recruitment/JobConfiguration.cs` y `JobStepConfiguration.cs`
- `DbSet<Job> Jobs` y `DbSet<JobStep> JobSteps` en `ApplicationDbContext` (+ `StampUpdatedAt` si lo usa: sumá `Job` si tiene `UpdatedAt`).
- Registro en `Infrastructure/DependencyInjection.cs`.
- Migración `AddJobEntities`.
- Tests: `Tests/Infrastructure/Recruitment/Repositories/JobRepositoryTests.cs`
- **Tocás los 6 repositorios de catálogo** para sobreescribir `IsInUseAsync` y sus tests (ver más abajo).
 
**`IJobRepository` — métodos** (todos reciben `tenantId` explícito y devuelven la entidad o `KeyNotFoundException`):
`GetByIdAsync(tenantId, id)` (con `Steps`, **no devuelve borrados**) · `GetAllAsync(tenantId, jobStatusId?, clientId?, isClosed?, isActive, pageNumber, pageSize)` · `NameExistsAmongOpenAsync(tenantId, clientId, name, excludeId)` · `CreateAsync(job)` · `UpdateDataAsync(tenantId, id, …campos…)` · `ChangeStatusAsync(tenantId, id, jobStatusId)` · `UpdateObservationsAsync(tenantId, id, texto)` · `SetStepsAsync(tenantId, id, idsEnOrden)` · `RequestDeletionAsync(tenantId, id, userId, moment)` · `CancelDeletionAsync(tenantId, id)` · `ConfirmDeletionAsync(tenantId, id, moment)` · `CloseAsync(tenantId, id, moment)`.
 
**Configuración EF (qué tiene que pasar):** tabla `Jobs`; `Id` sin generación; `Name`, `Description`, `Observations` con sus máximos; `Seniority` con `HasConversion<int>()`; **FKs con `Restrict`** a `Areas`, `SubAreas`, `Clients`, `JobStatuses`, `SearchReasons`; índices `(TenantId, ClientId, Name)` y `(TenantId, OpenDate)`; `Steps` como colección con acceso por campo (`PropertyAccessMode.Field`) y borrado en cascada de los `JobStep`; en `JobSteps`: FK `ProcessStepId → ProcessSteps` con `Restrict`, índice **único** `(JobId, Order)` y `(JobId, ProcessStepId)`.
 
🧪 **Tests — `JobRepositoryTests`** (cada uno siembra los jobs que necesita)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetByIdAsync_Existing_ReturnsJobWithStepsOrdered` | Job con 3 pasos. | `GetByIdAsync(A, id)` | El job con sus 3 pasos en orden 1–3. |
| `GetByIdAsync_UnknownId_ThrowsKeyNotFoundException` | — | `GetByIdAsync` | `KeyNotFoundException` |
| `GetByIdAsync_OtherTenant_ThrowsKeyNotFoundException` | Job en B. | `GetByIdAsync(A, id)` | `KeyNotFoundException` |
| `GetByIdAsync_DeletedJob_ThrowsKeyNotFoundException` | Job con borrado confirmado. | `GetByIdAsync` | `KeyNotFoundException` (D-14) |
| `GetAllAsync_ReturnsOnlyTenantJobsAndHidesDeletedByDefault` | 3 jobs en A (1 borrado), 2 en B. | `GetAllAsync(A, null, null, null, true, 1, 10)` | 2 items. |
| `GetAllAsync_WithIsActiveFalse_ReturnsOnlyDeleted` | Idem. | `isActive=false` | El borrado. |
| `GetAllAsync_FiltersByJobStatus` | Jobs con 2 estados. | `jobStatusId = X` | Sólo ese estado. |
| `GetAllAsync_FiltersByClient` | Jobs de 2 clientes. | `clientId = X` | Sólo ese cliente. |
| `GetAllAsync_FiltersByIsClosed` | 1 cerrado + 2 abiertos. | `isClosed=true` / `false` | Cerrados / abiertos. |
| `GetAllAsync_OrdersByOpenDateDescThenId` | Jobs con distintas fechas (sembrá con fechas manuales). | `GetAllAsync` | Más nuevo primero. |
| `GetAllAsync_Paging_ReturnsTotalAndPage` | 25 jobs. | Página 2 tamaño 10 | 10 items, total 25. |
| `NameExistsAmongOpenAsync_SameClientOpenJob_ReturnsTrue` | "Backend" abierto, cliente X. | `NameExistsAmongOpenAsync(A, X, "Backend", null)` | `true` |
| `NameExistsAmongOpenAsync_ClosedJobSameName_ReturnsFalse` | "Backend" cerrado. | Idem | `false` |
| `NameExistsAmongOpenAsync_DeletedJobSameName_ReturnsFalse` | "Backend" borrado. | Idem | `false` |
| `NameExistsAmongOpenAsync_OtherClient_ReturnsFalse` | "Backend" de cliente Y. | Consultar con cliente X | `false` |
| `NameExistsAmongOpenAsync_DifferentCaseAndSpaces_ReturnsTrue` | "Backend". | `"  BACKEND "` | `true` |
| `NameExistsAmongOpenAsync_ExcludingOwnId_ReturnsFalse` | Un solo job. | Excluyendo su id | `false` |
| `CreateAsync_PersistsJobWithSteps` | Job con pasos. | `CreateAsync` y leer | Persistido con los pasos. |
| `UpdateDataAsync_ChangesFieldsAndStampsUpdatedAt` | Job existente. | `UpdateDataAsync` | Persistido y `UpdatedAt`. |
| `ChangeStatusAsync_ChangesStatus` | Job. | `ChangeStatusAsync` | Estado nuevo persistido. |
| `UpdateObservationsAsync_ChangesObservations` | Job. | Idem | Persistido. |
| `SetStepsAsync_ReplacesStepsAndOrdersFromOne` | Job con 3 pasos; 2 ids nuevos. | `SetStepsAsync` | Quedan 2, orden 1–2; los viejos **no** quedan huérfanos en la tabla. |
| `RequestDeletionAsync_SetsFieldsAndDoesNotDelete` | Job. | `RequestDeletionAsync` | Campos seteados; `IsActive` true. |
| `CancelDeletionAsync_ClearsRequest` | Job con pedido. | `CancelDeletionAsync` | Pedido limpio. |
| `ConfirmDeletionAsync_WithRequest_DeactivatesJob` | Job con pedido. | `ConfirmDeletionAsync` | `IsActive=false`. |
| `ConfirmDeletionAsync_WithoutRequest_ThrowsDeletionNotRequestedException` | Job sin pedido. | Idem | `DeletionNotRequestedException` |
| `CloseAsync_SetsCloseDate` | Job abierto. | `CloseAsync` | `CloseDate` persistido. |
| `CloseAsync_AlreadyClosed_ThrowsJobAlreadyClosedException` | Cerrado. | `CloseAsync` | `JobAlreadyClosedException` |
| `EveryWriteMethod_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]` por cada método de escritura. | Llamarlo con id inexistente y con tenant ajeno | `KeyNotFoundException` |
 
🧪 **Tests de `IsInUseAsync` en los 6 repositorios de catálogo** (esto es lo que pide D-01; hoy devuelven siempre `false`). Cada uno va en su `…RepositoryTests` y se ve igual:
 
| Repositorio | Cuándo está "en uso" | Tests |
|---|---|---|
| `JobStatusRepository` | Algún `Job` tiene ese `JobStatusId`. | `IsInUseAsync_ReferencedByJob_ReturnsTrue` · `…_NotReferenced_ReturnsFalse` · `…_ReferencedByJobOfOtherTenant_ReturnsFalse` |
| `AreaRepository` | Algún `Job.AreaId` **o** alguna `SubArea` (ya hecho en REC-03.2). | Mismos 3 para Job + los de subáreas. |
| `SubAreaRepository` | Algún `Job.SubAreaId`. | Los 3. |
| `ClientRepository` | Algún `Job.ClientId`. | Los 3. |
| `SearchReasonRepository` | Algún `Job.SearchReasonId`. | Los 3. |
| `ProcessStepRepository` | Algún `JobStep.ProcessStepId`. | Los 3. |
 
> Un job **borrado (soft)** o **cerrado** sigue contando como referencia (el dato histórico existe).
 
🛠️ **Funciones, paso a paso**
- **`GetByIdAsync`:** `Include(Steps)`, filtrar por `tenantId` e `IsActive`; si no está → `KeyNotFoundException`. Ordenar los pasos por `Order` al devolverlos.
- **`GetAllAsync`:** base por tenant + `IsActive == isActive` + filtros opcionales; orden `OpenDate` descendente y después `Id`; `CountAsync` antes de paginar.
- **`NameExistsAmongOpenAsync`:** normalizar el nombre; contar jobs del tenant y cliente con `IsActive` y sin `CloseDate`, mismo nombre en minúsculas, excluyendo `excludeId`.
- **Los métodos de escritura:** cargar el job (con tracking y con pasos si hace falta) filtrando por tenant, **llamar al método de la entidad** (nunca asignar propiedades a mano), `SaveChangesAsync`.
- **`SetStepsAsync`:** trampa clásica de EF: al reemplazar la colección tenés que dejar que EF borre los `JobStep` viejos (revisá en el test que no queden filas huérfanas) y que no choque el índice único `(JobId, Order)` mientras reemplaza.
- **Overrides de `IsInUseAsync`:** `AnyAsync` sobre `Jobs` (o `JobSteps`) con el id y el tenant.
 
**Trampa:** InMemory no valida índices únicos ni FKs. Que la migración los tenga igual: revisala a ojo en el archivo generado.
 
**Listo cuando:** [ ] todo en verde; [ ] migración `AddJobEntities` aplicada y revisada; [ ] los 6 catálogos ya no se pueden borrar si un job los usa.
 
---
 
### REC-08.3 — Application + tests
 
📁 **Creá en `MateHR.Application/Recruitment/Jobs/`:**
- `DTOs/`: `CreateJobDto`, `UpdateJobDto`, `ChangeJobStatusDto`, `UpdateJobObservationsDto`, `SetJobStepsDto`, `GetJobsRequest`, `JobResponse`, `JobStepResponse`.
- `Validators/`: uno por DTO que lo necesite (nombre, descripción, seniority con `IsInEnum`, `AreaId/SubAreaId/ClientId/JobStatusId/SearchReasonId` no vacíos, salarios ≥ 0 y `max ≥ min`, observaciones ≤ 4000, paginación, lista de pasos sin vacíos ni repetidos).
- `Interfaces/`: 11 interfaces (una por caso de uso) + `IJobReferenceChecker`.
- `Services/JobReferenceChecker.cs`.
- `Commands/`: `CreateJob`, `UpdateJob`, `ChangeJobStatus`, `UpdateJobObservations`, `SetJobSteps`, `RequestJobDeletion`, `CancelJobDeletion`, `ConfirmJobDeletion`, `CloseJob`.
- `Queries/`: `GetJobById`, `GetJobs`.
- `Mappings/JobMapping.cs` (Job → `JobResponse`, `JobStep` → `JobStepResponse`, `PagedResult`).
- DI en `Recruitment/DependencyInjection.cs`.
- Tests en `Tests/Application/Recruitment/Jobs/` (`Commands/…`, `Queries/…`, `Services/JobReferenceCheckerTests.cs`).
 
**`DTOs` clave**
- `CreateJobDto`: `Name`, `Description?`, `Seniority?` (nullable para detectar "no vino"), `AreaId`, `SubAreaId`, `ClientId`, `SalaryMin`, `SalaryMax`, `JobStatusId`, `SearchReasonId`, `Observations?`, `ProcessStepIds` (lista, por defecto vacía).
- `GetJobsRequest`: `JobStatusId?`, `ClientId?`, `IsClosed?`, `IsActive` (por defecto `true`), `PageNumber=1`, `PageSize=20`.
 
**`JobReferenceChecker` (la regla compartida por Create y Update)** — método `EnsureValidAsync(tenantId, areaId, subAreaId, clientId, jobStatusId?, searchReasonId, processStepIds, ct)`:
1. Trae área, subárea, cliente, estado y motivo con sus repos (`KeyNotFoundException` si no existe/otro tenant).
2. Si alguno está **inactivo** → `ValidationException` (D-19).
3. La subárea tiene que pertenecer al área → si no, `ValidationException`.
4. Cada paso de `processStepIds` debe existir en el tenant y estar activo (`KeyNotFoundException` / `ValidationException`).
 
🧪 **Tests — `JobReferenceCheckerTests`** (repos mockeados; helper que devuelve entidades válidas por defecto)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `EnsureValidAsync_AllReferencesValid_DoesNotThrow` | Todo existe y activo; subárea del área. | `EnsureValidAsync` | No lanza. |
| `EnsureValidAsync_UnknownArea_ThrowsKeyNotFoundException` | `IAreaRepository` lanza. | Idem | `KeyNotFoundException` |
| `EnsureValidAsync_UnknownSubAreaClientStatusOrReason_ThrowsKeyNotFoundException` | `[Theory]` con cada uno inexistente. | Idem | `KeyNotFoundException` |
| `EnsureValidAsync_SubAreaOfAnotherArea_ThrowsValidationException` | `subArea.AreaId != areaId`. | Idem | `ValidationException` |
| `EnsureValidAsync_InactiveReference_ThrowsValidationException` | `[Theory]`: área, subárea, cliente, estado, motivo inactivos. | Idem | `ValidationException` |
| `EnsureValidAsync_UnknownStep_ThrowsKeyNotFoundException` | Un paso inexistente. | Idem | `KeyNotFoundException` |
| `EnsureValidAsync_InactiveStep_ThrowsValidationException` | Un paso inactivo. | Idem | `ValidationException` |
| `EnsureValidAsync_EmptyStepList_DoesNotCheckSteps` | Lista vacía. | Idem | No lanza; el repo de pasos `Times.Never`. |
| `EnsureValidAsync_NullJobStatusId_SkipsStatusCheck` | `jobStatusId = null` (lo usa `UpdateJob`). | Idem | No consulta el repo de estados. |
 
🧪 **Tests — `CreateJobTests`** (mock del checker y de `IJobRepository`)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_ValidDto_CreatesJobWithStepsInOrder` | DTO válido con 3 pasos; checker OK; `NameExistsAmongOpenAsync → false`. | `ExecuteAsync` | `CreateAsync` 1 vez con un `Job` con tenant A, `IsActive`, `OpenDate` ≈ ahora y 3 pasos orden 1–3; response mapeado. |
| `ExecuteAsync_ValidDto_CallsReferenceCheckerWithDtoIds` | Idem. | `ExecuteAsync` | El checker recibió los ids del DTO y el tenant. |
| `ExecuteAsync_ReferenceCheckerThrows_PropagatesAndDoesNotCreate` | Checker lanza `KeyNotFoundException`/`ValidationException`. | `ExecuteAsync` | Propaga; `CreateAsync` `Times.Never`. |
| `ExecuteAsync_DuplicateNameForSameClient_ThrowsDuplicateEntityNameException` | `NameExistsAmongOpenAsync → true`. | `ExecuteAsync` | `DuplicateEntityNameException`; no crea. |
| `ExecuteAsync_NameWithSpaces_ChecksDuplicateWithTrimmedName` | `"  Backend "`. | `ExecuteAsync` | El repo recibió `"Backend"`. |
| `ExecuteAsync_InvalidDto_ThrowsValidationException` | `[Theory]`: nombre vacío, seniority `null`/inválido, salario negativo, max < min, pasos repetidos, `Guid.Empty` en ids. | `ExecuteAsync` | `ValidationException`; repo y checker sin llamadas. |
| `ExecuteAsync_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException` |
 
🧪 **Tests — `UpdateJobTests`, `ChangeJobStatusTests`, `UpdateJobObservationsTests`, `SetJobStepsTests`**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `UpdateJob_ValidDto_UpdatesAndMaps` | Job existente; checker OK; sin duplicado. | `ExecuteAsync(id, dto)` | `UpdateDataAsync` 1 vez con los datos; response mapeado. |
| `UpdateJob_ChecksNameExcludingOwnId` | Cualquiera. | `ExecuteAsync` | `NameExistsAmongOpenAsync(…, excludeId: id)`. |
| `UpdateJob_DuplicateName_ThrowsDuplicateEntityNameException` | Duplicado. | `ExecuteAsync` | `DuplicateEntityNameException` |
| `UpdateJob_UnknownJob_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `UpdateJob_ClosedJob_ThrowsJobAlreadyClosedException` | Repo/dominio lanza. | `ExecuteAsync` | Propaga (409). |
| `UpdateJob_InvalidDto_ThrowsValidationException` | Datos inválidos. | `ExecuteAsync` | `ValidationException`; repo sin llamadas. |
| `ChangeJobStatus_ExistingActiveStatus_ChangesStatus` | Estado existente y activo. | `ExecuteAsync(id, dto)` | `ChangeStatusAsync` 1 vez. |
| `ChangeJobStatus_UnknownStatus_ThrowsKeyNotFoundException` / `…_InactiveStatus_ThrowsValidationException` | Estado inexistente / inactivo. | `ExecuteAsync` | Excepción correspondiente; `ChangeStatusAsync` `Times.Never`. |
| `ChangeJobStatus_UnknownJob_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `UpdateJobObservations_Valid_UpdatesObservations` | Texto válido. | `ExecuteAsync` | `UpdateObservationsAsync` 1 vez. |
| `UpdateJobObservations_TooLong_ThrowsValidationException` | 4001 caracteres. | `ExecuteAsync` | `ValidationException` |
| `UpdateJobObservations_NullClearsObservations` | `null`. | `ExecuteAsync` | Se llama con `null`. |
| `SetJobSteps_ValidIds_ReplacesSteps` | 3 ids activos y existentes. | `ExecuteAsync` | `SetStepsAsync(A, id, ids)` 1 vez. |
| `SetJobSteps_DuplicateIds_ThrowsValidationException` | `[a, b, a]`. | `ExecuteAsync` | `ValidationException` |
| `SetJobSteps_UnknownStep_ThrowsKeyNotFoundException` / `…_InactiveStep_ThrowsValidationException` | Paso inexistente / inactivo. | `ExecuteAsync` | Excepción correspondiente. |
| `SetJobSteps_EmptyList_ClearsSteps` | `[]`. | `ExecuteAsync` | `SetStepsAsync` con lista vacía. |
| `AllUpdateCommands_NoTenant_ThrowUnauthorizedAccessException` | `[Theory]` con los 4 casos de uso. | `ExecuteAsync` | `UnauthorizedAccessException` |
 
🧪 **Tests — Deletion y Close**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `RequestJobDeletion_ActiveJob_CallsRepoWithCurrentUser` | `ICurrentUserContext.CurrentUserId = U`. | `ExecuteAsync(id)` | `RequestDeletionAsync(A, id, U, ahora≈)`; response con el pedido. |
| `RequestJobDeletion_NoCurrentUser_ThrowsUnauthorizedAccessException` | `CurrentUserId = null`. | `ExecuteAsync` | `UnauthorizedAccessException`; repo sin llamadas. |
| `RequestJobDeletion_UnknownJob_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `CancelJobDeletion_JobWithRequest_ClearsRequest` | Job con pedido. | `ExecuteAsync(id)` | `CancelDeletionAsync` 1 vez; response sin pedido. |
| `CancelJobDeletion_UnknownJob_ThrowsKeyNotFoundException` | — | `ExecuteAsync` | `KeyNotFoundException` |
| `ConfirmJobDeletion_JobWithRequest_SoftDeletes` | Job con pedido. | `ExecuteAsync(id)` | `ConfirmDeletionAsync` 1 vez; response con `IsActive=false`. |
| `ConfirmJobDeletion_WithoutRequest_ThrowsDeletionNotRequestedException` | Repo lanza esa excepción. | `ExecuteAsync` | Propaga (409). |
| `CloseJob_OpenJob_ClosesAndReturnsCloseDate` | Job abierto. | `ExecuteAsync(id)` | `CloseAsync` 1 vez; response con `CloseDate`. |
| `CloseJob_AlreadyClosed_ThrowsJobAlreadyClosedException` | Repo lanza. | `ExecuteAsync` | Propaga (409). |
| `DeletionAndClose_NoTenant_ThrowUnauthorizedAccessException` | `[Theory]` con los 4 casos de uso. | `ExecuteAsync` | `UnauthorizedAccessException` |
 
🧪 **Tests — Queries**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetJobById_Existing_ReturnsResponseWithOrderedSteps` | Job con pasos. | `ExecuteAsync(id)` | Response con pasos en orden y `IsClosed`/`IsOpen` correctos. |
| `GetJobById_UnknownOrOtherTenantOrDeleted_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `GetJobs_ForwardsAllFiltersAndPaging` | Request con estado, cliente, `IsClosed=true`, `IsActive=true`, página 2, tamaño 5. | `ExecuteAsync` | Repo llamado con esos valores; `PagedResult` mapeado con el total. |
| `GetJobs_DefaultRequest_AsksOnlyActiveJobs` | Request vacío. | `ExecuteAsync` | `isActive == true`, página 1, tamaño 20. |
| `GetJobs_InvalidPaging_ThrowsValidationException` | Página 0, tamaño 101. | `ExecuteAsync` | `ValidationException` |
| `GetJobs_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException` |
 
🛠️ **Funciones, paso a paso (una por vez, empezando por `JobReferenceChecker` y `CreateJob`)**
- **`CreateJob`:** validar DTO → tenant → `checker.EnsureValidAsync(...)` → `NameExistsAmongOpenAsync(tenant, clientId, nombreTrim, null)` ⇒ duplicado → armar `Job` (el constructor valida) → `SetSteps(dto.ProcessStepIds)` → `CreateAsync` → mapear.
- **`UpdateJob`:** validar → tenant → `GetByIdAsync` (404) → `checker` (con `jobStatusId = null`: el estado se cambia por su propio caso de uso) → duplicado excluyendo el propio id → `UpdateDataAsync` → mapear.
- **`ChangeJobStatus`:** validar → tenant → estado existente y activo → `ChangeStatusAsync` → mapear.
- **`UpdateJobObservations`:** validar → tenant → `UpdateObservationsAsync` → mapear.
- **`SetJobSteps`:** validar → tenant → checker (sólo pasos) → `SetStepsAsync` → mapear.
- **`RequestJobDeletion`:** tenant → `CurrentUserId` (si es `null` → `UnauthorizedAccessException`) → `RequestDeletionAsync(tenant, id, userId, ahora)` → mapear.
- **`CancelJobDeletion` / `ConfirmJobDeletion` / `CloseJob`:** tenant → llamar al método del repo con `ahora` donde corresponda → mapear.
- **`GetJobById` / `GetJobs`:** tenant → repo → mapear (`GetJobs` valida paginación).
 
**Listo cuando:** [ ] los 11 casos de uso + el checker registrados en DI; [ ] todos los tests en verde; [ ] mapping válido (`AssertConfigurationIsValid`); [ ] `ConfirmJobDeletion` sin pedido da 409, no 500.
 
---
 
### REC-08.4 — Api + tests
 
📁 **Creá:** `MateHR.Api/Controllers/v1/Recruitment/JobsController.cs` y `Tests/Api/Controllers/v1/Recruitment/JobsControllerTests.cs`. Para sembrar vas a necesitar helpers nuevos en `CustomWebApplicationFactory`: `SeedClient`, `SeedSubArea`, `SeedSearchReason`, `SeedProcessStep`, `SeedCandidateProcessStatus` y `SeedJob(...)` (con parámetros por defecto razonables, igual que `SeedArea`).
 
| Método | Ruta | Policy |
|---|---|---|
| POST | `/api/v1/recruitment/jobs` | RequireRecruiter |
| GET | `/api/v1/recruitment/jobs?jobStatusId=&clientId=&isClosed=&isActive=&pageNumber=&pageSize=` | RequireRecruiter (`isActive=false` sólo Admin) |
| GET | `/api/v1/recruitment/jobs/{id}` | RequireRecruiter |
| PUT | `/api/v1/recruitment/jobs/{id}` | RequireRecruiter |
| PATCH | `/api/v1/recruitment/jobs/{id}/status` | RequireRecruiter |
| PATCH | `/api/v1/recruitment/jobs/{id}/observations` | RequireRecruiter |
| PUT | `/api/v1/recruitment/jobs/{id}/steps` | RequireRecruiter |
| POST | `/api/v1/recruitment/jobs/{id}/deletion-request` | RequireRecruiter |
| POST | `/api/v1/recruitment/jobs/{id}/deletion-cancel` | RequireTenantAdmin |
| POST | `/api/v1/recruitment/jobs/{id}/deletion-confirm` | RequireTenantAdmin |
| POST | `/api/v1/recruitment/jobs/{id}/close` | RequireRecruiter |
 
🧪 **Tests** (siempre con un tenant sembrado con todos sus catálogos)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Endpoints_WithoutToken_Returns401` | Sin token. | Cualquier endpoint | 401 |
| `Endpoints_WithEmployeeToken_Returns403` | Employee. | Cualquier endpoint | 403 |
| `Create_WithRecruiterToken_Returns201WithLocation` | Recruiter; DTO válido con ids reales. | `POST` | 201, `Location`, response con 3 pasos ordenados. |
| `Create_WithAdminToken_Returns201` | Admin. | `POST` | 201 |
| `Create_UnknownAreaOrClientOrReason_Returns404` | Un id inexistente. | `POST` | 404 |
| `Create_SubAreaOfAnotherArea_Returns400` | Subárea de otra área. | `POST` | 400 |
| `Create_InactiveCatalog_Returns400` | Cliente desactivado. | `POST` | 400 |
| `Create_DuplicateNameSameClient_Returns409` | Job abierto con ese nombre y cliente. | `POST` | 409 |
| `Create_SameNameOtherClient_Returns201` | Mismo nombre, otro cliente. | `POST` | 201 |
| `Create_InvalidBody_Returns400WithErrors` | Max < min, nombre vacío, seniority inválido, pasos repetidos. | `POST` | 400 con errores por campo. |
| `GetAll_FilterByStatus_ReturnsOnlyMatching` | Jobs con 2 estados. | `GET ?jobStatusId=` | Sólo los del estado. |
| `GetAll_FilterByIsClosed_ReturnsOnlyClosedOrOpen` | Abiertos y cerrados. | `GET ?isClosed=true` | Sólo los cerrados. |
| `GetAll_AsRecruiter_IsActiveFalseIsIgnored` | 1 job borrado. | Recruiter: `GET ?isActive=false` | No lo ve. |
| `GetAll_AsAdmin_IsActiveFalse_ReturnsDeletedJobs` | Idem. | Admin: `GET ?isActive=false` | Lo ve. |
| `GetAll_OnlyReturnsJobsOfMyTenant` | Jobs en A y B. | `GET` como A | Sólo los de A. |
| `GetById_Existing_Returns200WithSteps` | Job con pasos. | `GET /{id}` | 200 con pasos. |
| `GetById_UnknownOtherTenantOrDeleted_Returns404` | `[Theory]`. | `GET /{id}` | 404 |
| `Update_Returns200WithNewData` | Job abierto. | `PUT` | 200 |
| `Update_ClosedJob_Returns409` | Job cerrado. | `PUT` | 409 |
| `UpdateStatus_Returns200WithNewStatus` | Job y otro estado. | `PATCH /status` | 200 con el estado nuevo. |
| `UpdateStatus_UnknownStatus_Returns404` | Estado inexistente. | `PATCH` | 404 |
| `UpdateObservations_Returns200` / `…_TooLong_Returns400` | Texto válido / 4001. | `PATCH /observations` | 200 / 400 |
| `SetSteps_AsRecruiter_Returns200WithOrderedSteps` | 3 pasos. | `PUT /steps` | 200 con orden 1–3. |
| `SetSteps_DuplicateIds_Returns400` | `[a, b, a]`. | `PUT /steps` | 400 |
| `RequestDeletion_AsRecruiter_Returns200AndJobStaysActive` | Job. | `POST /deletion-request` | 200; el job sigue visible. |
| `ConfirmDeletion_AsRecruiter_Returns403` | Recruiter. | `POST /deletion-confirm` | 403 |
| `ConfirmDeletion_AsAdminWithRequest_Returns200AndJobDisappears` | Pedido hecho. | Confirmar y luego `GET /{id}` | 200 y después 404. |
| `ConfirmDeletion_WithoutRequest_Returns409` | Sin pedido. | `POST /deletion-confirm` | 409 (no 500). |
| `CancelDeletion_AsAdmin_Returns200AndRequestCleared` | Pedido hecho. | `POST /deletion-cancel` | 200; el job queda sin pedido. |
| `CancelDeletion_AsRecruiter_Returns403` | Recruiter. | Idem | 403 |
| `Close_Returns200WithCloseDate` | Job abierto. | `POST /close` | 200 con `closeDate`; `isClosed:true`. |
| `Close_Twice_Returns409` | Cerrado. | `POST /close` | 409 |
| `Delete_CatalogReferencedByJob_Returns409` | Un job usa un Area / SubArea / Client / JobStatus / SearchReason / ProcessStep. | `DELETE` de cada catálogo (`[Theory]`) | 409 (el test de "en uso" que quedó pendiente en cada catálogo del molde). |
| `Delete_ClosedJobStillReferencesCatalogs_Returns409` | Job cerrado usando un Area. | `DELETE /areas/{id}` | 409 |
 
🛠️ **Controller, paso a paso:** atributos de clase `[ApiController]`, ruta, `[Produces]`, `[Authorize(Policy = RequireRecruiter)]`; constructor con las 11 interfaces; helper "es Admin"; `GET` lista: si no es Admin y `IsActive == false` → forzar `IsActive = true`; `POST` → `CreatedAtAction(nameof(GetById), …)`; los endpoints de `deletion-cancel` y `deletion-confirm` con `[Authorize(Policy = RequireTenantAdmin)]`.
 
**Listo cuando (REC-08 completo):** [ ] 4 subtickets en verde; [ ] migración `AddJobEntities`; [ ] los tests "en uso" de cada catálogo agregados y verdes; [ ] suite completa.
 
 
---
 
## BLOQUE 8 — REC-09 · Candidatos y REC-10 · Procesos de selección
 
> Orden: **REC-09 completo (sin historial) → REC-10.1 a .4 → REC-10.5** (que engancha el historial y la regla de borrado). Así se corta la dependencia circular (H-11).
 
### REC-09 · Candidatos
 
**Historia de usuario (épica):** Como recruiter/admin quiero crear, editar, listar, ver y eliminar candidatos (datos personales, contacto, ubicación, comentarios) para llevar mi base de talento.
 
**Depende de:** nada nuevo (el historial llega en REC-10.5).
 
**Reglas de datos (D-06):** nombre y apellido ≤ 100; DNI entero entre 1.000.000 y 99.999.999; teléfono **obligatorio** ≤ 30 (texto, para no perder ceros); email obligatorio, ≤ 320, formato válido, **guardado en minúsculas y sin espacios**; LinkedIn opcional ≤ 300, URL absoluta `http`/`https` si viene; `Province` y `Country` obligatorios y definidos; ubicación opcional ≤ 100; comentarios opcionales ≤ 4000. El email es único **por tenant**.
 
#### REC-09.1 — Domain + tests
 
📁 **Creá:** `MateHR.Domain/Recruitment/Entities/Candidate.cs` y `Tests/Domain/Recruitment/Entities/CandidateTests.cs`.
 
**Propiedades (`private set`):** `Id`, `TenantId`, `FirstName`, `LastName`, `Dni`, `Phone`, `Email`, `LinkedInUrl?`, `Province`, `Country`, `Location?`, `Comments?`, `CreationDate`, `LastActivity`, `IsExternallyCreated`, `ConsentAcceptedAt?`.
**Operaciones:** constructor `(tenantId, firstName, lastName, dni, phone, email, linkedInUrl?, province, country, location?, comments?, isExternallyCreated)`; `Update(...)` con los mismos datos editables; `UpdateComments(texto)`; `RecordActivity(moment)`; `AcceptPrivacyPolicy(moment)`.
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_ValidData_SetsDefaults` | Datos válidos (helper `CreateCandidate`). | Construir | `Id` no vacío; `CreationDate` ≈ ahora; **`LastActivity == CreationDate`**; `ConsentAcceptedAt == null`; `IsExternallyCreated == false`. |
| `Constructor_ExternallyCreated_SetsFlag` | `isExternallyCreated: true`. | Construir | `true` |
| `Constructor_EmptyTenant_ThrowsArgumentException` | `Guid.Empty`. | Construir | `ArgumentException` |
| `Constructor_BlankOrTooLongFirstOrLastName_ThrowsArgumentException` | `[Theory]`. | Construir | `ArgumentException` |
| `Constructor_NamesWithSpaces_AreTrimmed` | `"  Ana "`, `" Pérez  "`. | Construir | Recortados. |
| `Constructor_DniOutOfRange_ThrowsArgumentException` | `[Theory]`: `0`, `-5`, `999_999`, `100_000_000`. | Construir | `ArgumentException` (`dni`) |
| `Constructor_DniAtLimits_Works` | `1_000_000` y `99_999_999`. | Construir | No lanza. |
| `Constructor_BlankOrTooLongPhone_ThrowsArgumentException` | `""`, `"   "`, 31 caracteres. | Construir | `ArgumentException` |
| `Constructor_PhoneWithLeadingZero_KeepsIt` | `"011 4444-5555"` / `"0351..."`. | Construir | Se conserva tal cual (trimmeado). |
| `Constructor_NormalizesEmail` | `"  ANA@Mail.COM "`. | Construir | `"ana@mail.com"` |
| `Constructor_InvalidOrTooLongEmail_ThrowsArgumentException` | `[Theory]`: vacío, `"sin-arroba"`, `Max+1`. | Construir | `ArgumentException` |
| `Constructor_UndefinedProvinceOrCountry_ThrowsArgumentOutOfRangeException` | `(Province)0`, `(Country)99`. | Construir | `ArgumentOutOfRangeException` |
| `Constructor_LinkedInNullOrBlank_StoresNull` | `null` y `"  "`. | Construir | `LinkedInUrl == null` |
| `Constructor_LinkedInRelativeOrNotHttp_ThrowsArgumentException` | `"linkedin.com/in/ana"`, `"ftp://x"`. | Construir | `ArgumentException` |
| `Constructor_LinkedInTooLong_ThrowsArgumentException` | `Max+1`. | Construir | `ArgumentException` |
| `Constructor_LocationOrCommentsTooLong_ThrowsArgumentException` | `Max+1` en cada una. | Construir | `ArgumentException` |
| `Constructor_LocationAndCommentsNull_Works` | `null`. | Construir | No lanza. |
| `Update_ValidData_ChangesFieldsAndTouchesActivity` | Candidato; valores **distintos**. | `Update` | Cambió todo; `LastActivity` ≈ ahora. |
| `Update_InvalidData_ThrowsAndKeepsEverything` | `[Theory]` con un dato inválido por vez. | `Update` | Excepción y **ningún** campo cambió. |
| `UpdateComments_Valid_ChangesAndTouchesActivity` | Candidato. | `UpdateComments("nota")` | Cambió; `LastActivity` actualizado. |
| `UpdateComments_TooLong_ThrowsAndKeepsValue` | `Max+1`. | `UpdateComments` | `ArgumentException`; sin cambio. |
| `RecordActivity_LaterMoment_UpdatesLastActivity` | `moment = CreationDate + 1 día`. | `RecordActivity` | `LastActivity == moment` |
| `RecordActivity_BeforeCreationDate_ThrowsArgumentOutOfRangeException` | `moment = CreationDate - 1`. | `RecordActivity` | `ArgumentOutOfRangeException` |
| `RecordActivity_OlderThanLastActivity_KeepsLastActivity` | Actividad ya registrada hoy; `moment` de ayer pero posterior a la creación. | `RecordActivity` | `LastActivity` no retrocede. |
| `AcceptPrivacyPolicy_SetsConsentDate` | Candidato. | `AcceptPrivacyPolicy(moment)` | `ConsentAcceptedAt == moment` |
| `AcceptPrivacyPolicy_Twice_KeepsFirstDate` | Ya aceptó. | Llamar otra vez | No cambia la fecha. |
 
🛠️ **Funciones:** el constructor y `Update` validan **todo** primero y asignan al final (H-03). `RecordActivity` ignora momentos anteriores a `LastActivity` pero falla si son anteriores a `CreationDate`. Para validar la URL: `Uri.TryCreate(valor, UriKind.Absolute, …)` y esquema `http`/`https`.
 
#### REC-09.2 — Infrastructure + tests
 
📁 **Creá:** `ICandidateRepository` (Domain), `CandidateRepository`, `CandidateConfiguration`, `DbSet<Candidate> Candidates`, migración `AddCandidateEntity`, `CandidateRepositoryTests`.
 
**Métodos:** `GetByIdAsync(tenantId, id)` · `FindByEmailAsync(tenantId, email)` (devuelve `null`, es la única excepción a "nunca null": lo usa el apply) · `EmailExistsAsync(tenantId, email, excludeId)` · `GetAllAsync(tenantId, search?, pageNumber, pageSize)` · `CreateAsync` · `UpdateAsync(candidate)` · `RecordActivityAsync(tenantId, id, moment)` · `DeleteAsync(tenantId, id)`.
**Configuración:** `Province` y `Country` con `HasConversion<int>()`; máximos de cada texto; índice **único** `(TenantId, Email)` y no único `(TenantId, Dni)`.
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetByIdAsync_Existing_ReturnsCandidate` | Candidato en A. | `GetByIdAsync` | El candidato. |
| `GetByIdAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `GetByIdAsync` | `KeyNotFoundException` |
| `FindByEmailAsync_ExistingEmail_ReturnsCandidate` | Candidato "ana@mail.com". | `FindByEmailAsync(A, "ana@mail.com")` | El candidato. |
| `FindByEmailAsync_MixedCaseAndSpaces_FindsCandidate` | Idem. | `"  ANA@Mail.com "` | El candidato. |
| `FindByEmailAsync_Unknown_ReturnsNull` | — | `FindByEmailAsync` | `null` |
| `FindByEmailAsync_OtherTenant_ReturnsNull` | Candidato en B. | Buscar en A | `null` |
| `EmailExistsAsync_Existing_ReturnsTrue` / `…_ExcludingOwnId_ReturnsFalse` / `…_OtherTenant_ReturnsFalse` | Un candidato. | Los 3 casos | `true` / `false` / `false` |
| `GetAllAsync_ReturnsOnlyTenantCandidatesWithPaging` | 25 en A, 5 en B. | Página 1 tamaño 10 | 10 items, total 25. |
| `GetAllAsync_SearchByNameLastNameOrEmail_Filters` | "Ana Pérez", "Juan Gómez". | `search="pérez"`, `"JUAN@"` | Sólo el que corresponde (insensible a mayúsculas). |
| `GetAllAsync_SearchByDni_FindsExactMatch` | Candidato con DNI 30123456. | `search="30123456"` | Lo encuentra. |
| `GetAllAsync_BlankSearch_ReturnsAll` | Varios. | `search="  "` | Todos. |
| `GetAllAsync_OrdersByLastActivityDescThenId` | Candidatos con actividad distinta. | `GetAllAsync` | El más reciente primero. |
| `CreateAsync_Persists` | Candidato. | `CreateAsync` | Persistido con todos sus campos. |
| `UpdateAsync_PersistsChanges` | Candidato guardado y luego modificado con `Update`. | `UpdateAsync` | Cambios en la base. |
| `RecordActivityAsync_UpdatesLastActivity` | Candidato. | `RecordActivityAsync(A, id, momento)` | `LastActivity` actualizado. |
| `RecordActivityAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | Idem | `KeyNotFoundException` |
| `DeleteAsync_Removes` / `DeleteAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | Candidato. | `DeleteAsync` | Se borra / `KeyNotFoundException` |
 
🛠️ **Funciones:** todas filtran por `tenantId`; `FindByEmailAsync` normaliza (`Trim().ToLowerInvariant()`); `GetAllAsync`: si `search` es numérico, además compara el DNI exacto; el resto por `Contains` sobre nombre, apellido y email en minúsculas; orden `LastActivity` desc, `Id`.
 
#### REC-09.3 — Application + tests
 
📁 **Creá** `MateHR.Application/Recruitment/Candidates/`: DTOs (`CreateCandidateDto`, `UpdateCandidateDto`, `GetCandidatesRequest` con `Search?`, página y tamaño, `CandidateResponse`), validadores (con los mismos límites que el dominio, `Province`/`Country` nullable + `IsInEnum`), interfaces, `CreateCandidate`, `UpdateCandidate`, `DeleteCandidate`, `GetCandidateById`, `GetCandidates`, `CandidateMapping`, DI, y tests en `Tests/Application/Recruitment/Candidates/`.
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Create_ValidDto_CreatesInternalCandidate` | DTO válido; `EmailExistsAsync → false`. | `ExecuteAsync` | `CreateAsync` con tenant A, `IsExternallyCreated == false`, mail normalizado; response mapeado. |
| `Create_DuplicateEmail_ThrowsEmailAlreadyExistsException` | `EmailExistsAsync → true`. | `ExecuteAsync` | `EmailAlreadyExistsException`; no crea. |
| `Create_InvalidDto_ThrowsValidationException` | `[Theory]`: nombre vacío, DNI fuera de rango, teléfono vacío, mail inválido, provincia `null`/inválida, país inválido, LinkedIn relativo, comentarios 4001. | `ExecuteAsync` | `ValidationException`; repo sin llamadas. |
| `Create_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException` |
| `Update_ValidDto_UpdatesCandidate` | Candidato existente. | `ExecuteAsync(id, dto)` | `UpdateAsync` 1 vez con los cambios; response. |
| `Update_EmailOfAnotherCandidate_ThrowsEmailAlreadyExistsException` | `EmailExistsAsync(…, id) → true`. | `ExecuteAsync` | `EmailAlreadyExistsException` |
| `Update_ChecksEmailExcludingOwnId` | Cualquiera. | `ExecuteAsync` | `excludeId == id` |
| `Update_UnknownCandidate_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `Update_InvalidDto_ThrowsValidationException` | Datos inválidos. | `ExecuteAsync` | `ValidationException` |
| `Delete_ExistingCandidate_Deletes` | Candidato. | `ExecuteAsync(id)` | `DeleteAsync` 1 vez. |
| `Delete_UnknownCandidate_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `GetById_Existing_ReturnsMappedResponse` | Candidato. | `ExecuteAsync(id)` | Response con todos los campos. |
| `GetById_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `GetCandidates_ForwardsSearchAndPaging` | `search="ana"`, página 2, tamaño 10. | `ExecuteAsync` | Repo llamado con esos valores; `PagedResult` mapeado. |
| `GetCandidates_InvalidPaging_ThrowsValidationException` | Página 0 / tamaño 101. | `ExecuteAsync` | `ValidationException` |
| `AnyCandidateUseCase_NoTenant_ThrowsUnauthorizedAccessException` | `[Theory]` por caso de uso. | `ExecuteAsync` | `UnauthorizedAccessException` |
 
🛠️ **Funciones:** `CreateCandidate`: validar → tenant → mail normalizado → `EmailExistsAsync(tenant, mail, null)` ⇒ `EmailAlreadyExistsException` → `new Candidate(..., isExternallyCreated: false)` → `CreateAsync` → mapear. `UpdateCandidate`: validar → tenant → `GetByIdAsync` → si el mail cambió, chequear unicidad excluyendo el propio → `candidate.Update(...)` → `UpdateAsync` → mapear. `DeleteCandidate`: tenant → `GetByIdAsync` → `DeleteAsync` (la regla "con procesos no se borra" llega en REC-10.5).
 
#### REC-09.4 — Api + tests
 
📁 **Creá:** `CandidatesController` (`/api/v1/recruitment/candidates`) y `CandidatesControllerTests`. Policies: todo `RequireRecruiter`, **excepto `DELETE`, que es `RequireTenantAdmin`** (D-21: borrar datos personales es una acción de admin).
 
🧪 **Tests**
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Endpoints_WithoutToken_Returns401` / `…_WithEmployeeToken_Returns403` | Sin token / Employee. | Cualquier endpoint | 401 / 403 |
| `Create_AsRecruiter_Returns201WithLocation` | Recruiter; body válido. | `POST` | 201, `Location`, `isExternallyCreated:false`. |
| `Create_DuplicateEmail_Returns409` | Candidato con ese mail (otro case). | `POST` | 409 |
| `Create_SameEmailInOtherTenant_Returns201` | Mail en tenant B. | `POST` como A | 201 |
| `Create_InvalidBody_Returns400WithErrors` | Varios errores. | `POST` | 400 con errores por campo. |
| `GetAll_WithSearch_ReturnsMatches` | Varios candidatos. | `GET ?search=` | Sólo los que coinciden. |
| `GetAll_ReturnsOnlyMyTenant` | A y B. | `GET` | Sólo A. |
| `GetById_Existing_Returns200` / `…_OtherTenant_Returns404` | Candidatos. | `GET /{id}` | 200 / 404 |
| `Update_Returns200WithNewData` / `Update_EmailOfAnother_Returns409` | Dos candidatos. | `PUT` | 200 / 409 |
| `Delete_AsRecruiter_Returns403` / `Delete_AsAdmin_Returns204` | Candidato. | `DELETE` | 403 / 204 |
| `Delete_Unknown_Returns404` | Admin. | `DELETE` | 404 |
 
**Listo cuando (REC-09):** [ ] 4 subtickets en verde; [ ] migración `AddCandidateEntity`; [ ] mapping válido; [ ] el email es único por tenant y se guarda normalizado.
 
---
 
### REC-10 · Procesos de selección (`SelectionProcess`)
 
**Historia de usuario (épica):** Como recruiter/admin quiero registrar que un candidato participa de un job, con su estado y una observación, y poder listarlos, verlos, actualizarlos y eliminarlos.
 
**Depende de:** REC-07 (estado inicial), REC-08 (Job), REC-09 (Candidate), REC-00.6.
 
**Reglas clave:** un candidato no puede tener dos procesos en el mismo job (D-09); sólo se crean procesos en jobs **abiertos** (no cerrados, no borrados); si no se informa el estado, se usa el **inicial** del tenant; al crear o actualizar un proceso se registra actividad en el candidato.
 
#### REC-10.1 — Domain + tests
 
📁 **Creá:** `MateHR.Domain/Recruitment/Entities/SelectionProcess.cs` y `Tests/Domain/Recruitment/Entities/SelectionProcessTests.cs`.
**Propiedades:** `Id`, `TenantId`, `JobId`, `CandidateId`, `CandidateProcessStatusId`, `Observation?` (≤ 4000), `CreatedAt`, `LastUpdate`. **Operaciones:** constructor `(tenantId, jobId, candidateId, statusId, observation?)`, `ChangeStatus(statusId, moment)`, `UpdateObservation(texto, moment)`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Constructor_ValidData_SetsDefaults` | Ids válidos. | Construir | `Id` no vacío; `CreatedAt ≈ ahora`; `LastUpdate == CreatedAt`. |
| `Constructor_AnyEmptyId_ThrowsArgumentException` | `[Theory]`: tenant, job, candidato, estado vacíos. | Construir | `ArgumentException` |
| `Constructor_ObservationTooLong_ThrowsArgumentException` | `Max+1`. | Construir | `ArgumentException` |
| `Constructor_ObservationNullOrBlank_StoresNull` | `null` / `"  "`. | Construir | `null` |
| `ChangeStatus_ValidId_ChangesStatusAndLastUpdate` | Proceso; otro estado; `moment` posterior. | `ChangeStatus` | Estado nuevo; `LastUpdate == moment`. |
| `ChangeStatus_EmptyId_ThrowsAndKeepsStatus` | `Guid.Empty`. | `ChangeStatus` | `ArgumentException`; sin cambio. |
| `ChangeStatus_MomentBeforeCreatedAt_ThrowsArgumentOutOfRangeException` | `moment < CreatedAt`. | `ChangeStatus` | `ArgumentOutOfRangeException`; sin cambio. |
| `UpdateObservation_Valid_ChangesAndTrimsAndStampsLastUpdate` | Proceso. | `UpdateObservation("  nota ", moment)` | `"nota"`; `LastUpdate`. |
| `UpdateObservation_TooLong_ThrowsAndKeepsValue` | `Max+1`. | Idem | `ArgumentException`; sin cambio. |
| `UpdateObservation_Null_ClearsObservation` | Proceso con nota. | `UpdateObservation(null, moment)` | `null` |
 
#### REC-10.2 — Infrastructure + tests
 
📁 **Creá:** `ISelectionProcessRepository` (Domain), `SelectionProcessRepository`, `SelectionProcessConfiguration`, `DbSet<SelectionProcess> SelectionProcesses`, migración `AddSelectionProcessEntity`, `SelectionProcessRepositoryTests`. **Tocás** `CandidateProcessStatusRepository` (`IsInUseAsync` override).
**Métodos:** `GetByIdAsync` · `GetAllAsync(tenantId, jobId?, candidateId?, statusId?, page, size)` · `GetByCandidateAsync(tenantId, candidateId)` · `ExistsAsync(tenantId, jobId, candidateId)` · `ExistsForCandidateAsync(tenantId, candidateId)` · `CreateAsync` · `UpdateAsync(tenantId, id, statusId, observation, moment)` · `DeleteAsync`.
**Configuración:** FKs a `Jobs`, `Candidates`, `CandidateProcessStatuses` con `Restrict`; índice **único** `(JobId, CandidateId)`; índice `(TenantId, CandidateId)`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetByIdAsync_Existing_ReturnsProcess` / `…_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | Procesos. | `GetByIdAsync` | El proceso / `KeyNotFoundException` |
| `GetAllAsync_FiltersByJobCandidateAndStatus` | Procesos variados. | Cada filtro por separado y combinados | Sólo los que coinciden. |
| `GetAllAsync_OnlyTenantAndOrderedByLastUpdateDesc` | A y B con fechas distintas. | `GetAllAsync(A, …)` | Sólo A; más reciente primero. |
| `GetAllAsync_Paging_ReturnsTotal` | 25 procesos. | Página 2 tamaño 10 | 10 items, total 25. |
| `GetByCandidateAsync_ReturnsOnlyThatCandidatesProcessesOrderedByLastUpdateDesc` | 2 candidatos con procesos. | `GetByCandidateAsync(A, c1)` | Sólo los de c1, ordenados. |
| `GetByCandidateAsync_OtherTenant_ReturnsEmpty` | Procesos en B. | Consultar con A | Lista vacía. |
| `ExistsAsync_SameJobAndCandidate_ReturnsTrue` / `…_OtherJob_ReturnsFalse` / `…_OtherTenant_ReturnsFalse` | Un proceso. | `ExistsAsync` | `true` / `false` / `false` |
| `ExistsForCandidateAsync_WithProcess_ReturnsTrue` / `…_Without_ReturnsFalse` | Candidato con y sin procesos. | `ExistsForCandidateAsync` | `true` / `false` |
| `CreateAsync_Persists` | Proceso. | `CreateAsync` | Persistido. |
| `UpdateAsync_ChangesStatusObservationAndLastUpdate` | Proceso. | `UpdateAsync(A, id, estadoNuevo, "nota", momento)` | Persistido con `LastUpdate == momento`. |
| `UpdateAsync_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `UpdateAsync` | `KeyNotFoundException` |
| `DeleteAsync_Removes` / `…_UnknownOrOtherTenant_ThrowsKeyNotFoundException` | Proceso. | `DeleteAsync` | Se borra / excepción. |
| `CandidateProcessStatusRepository_IsInUseAsync_ReferencedByProcess_ReturnsTrue` / `…_NotReferenced_ReturnsFalse` / `…_OtherTenant_ReturnsFalse` | Estado usado por un proceso. | `IsInUseAsync` | `true` / `false` / `false` |
 
#### REC-10.3 — Application + tests
 
📁 **Creá** `MateHR.Application/Recruitment/SelectionProcesses/`: DTOs (`CreateSelectionProcessDto` con `JobId`, `CandidateId`, `CandidateProcessStatusId?`, `Observation?`; `UpdateSelectionProcessDto` con `CandidateProcessStatusId?`, `Observation?`; `GetSelectionProcessesRequest`; `SelectionProcessResponse`), validadores, interfaces, `CreateSelectionProcess`, `UpdateSelectionProcess`, `DeleteSelectionProcess`, `GetSelectionProcessById`, `GetSelectionProcesses`, mapping, DI y tests.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Create_ValidDtoWithStatus_CreatesProcessAndRecordsCandidateActivity` | Job abierto, candidato, estado activo existentes; `ExistsAsync → false`. | `ExecuteAsync` | `CreateAsync` 1 vez con tenant A; `candidateRepo.RecordActivityAsync` 1 vez. |
| `Create_WithoutStatus_UsesInitialStatus` | `CandidateProcessStatusId = null`; `GetInitialAsync` devuelve "Postulado". | `ExecuteAsync` | El proceso se crea con el id del inicial. |
| `Create_WithoutStatus_AndNoInitial_ThrowsInitialStatusNotConfiguredException` | `GetInitialAsync → null`. | `ExecuteAsync` | `InitialStatusNotConfiguredException`; no crea. |
| `Create_UnknownJobOrCandidateOrStatus_ThrowsKeyNotFoundException` | `[Theory]`: cada uno inexistente. | `ExecuteAsync` | `KeyNotFoundException` |
| `Create_InactiveStatus_ThrowsValidationException` | Estado inactivo. | `ExecuteAsync` | `ValidationException` |
| `Create_ClosedJob_ThrowsJobAlreadyClosedException` | Job con `IsClosed`. | `ExecuteAsync` | `JobAlreadyClosedException`; no crea. |
| `Create_DeletedJob_ThrowsKeyNotFoundException` | Repo de jobs lanza (borrado = 404). | `ExecuteAsync` | `KeyNotFoundException` |
| `Create_DuplicateJobAndCandidate_ThrowsSelectionProcessAlreadyExistsException` | `ExistsAsync → true`. | `ExecuteAsync` | `SelectionProcessAlreadyExistsException`; no crea ni registra actividad. |
| `Create_InvalidDto_ThrowsValidationException` | Ids vacíos; observación 4001. | `ExecuteAsync` | `ValidationException` |
| `Create_NoTenant_ThrowsUnauthorizedAccessException` | Tenant `null`. | `ExecuteAsync` | `UnauthorizedAccessException` |
| `Update_ChangesStatusAndObservation_CallsUpdateAsyncAndRecordsActivity` | Proceso; estado activo. | `ExecuteAsync(id, dto)` | `UpdateAsync` con ahora≈; actividad del candidato registrada. |
| `Update_OnlyObservation_KeepsCurrentStatus` | `CandidateProcessStatusId = null` en el DTO. | `ExecuteAsync` | Se mantiene el estado actual. |
| `Update_UnknownStatus_ThrowsKeyNotFoundException` / `…_InactiveStatus_ThrowsValidationException` | Estado inexistente / inactivo. | `ExecuteAsync` | Excepción correspondiente; no persiste. |
| `Update_UnknownProcess_ThrowsKeyNotFoundException` | Repo lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `Update_OnClosedJobProcess_IsAllowed` | Proceso de un job cerrado. | `ExecuteAsync` | Funciona (permite rechazar/cerrar procesos de un job ya cerrado). |
| `Delete_Existing_Deletes` / `Delete_Unknown_ThrowsKeyNotFoundException` | Proceso. | `ExecuteAsync` | `DeleteAsync` 1 vez / excepción. |
| `GetById_Existing_ReturnsMapped` / `GetById_Unknown_ThrowsKeyNotFoundException` | Proceso. | `ExecuteAsync` | Response / excepción. |
| `GetAll_ForwardsFiltersAndPaging` | `jobId`, `candidateId`, `statusId`, página 2, tamaño 5. | `ExecuteAsync` | Repo llamado con esos valores. |
| `GetAll_InvalidPaging_ThrowsValidationException` | Página 0. | `ExecuteAsync` | `ValidationException` |
 
🛠️ **`CreateSelectionProcess`, paso a paso:** validar → tenant → job (`IJobRepository.GetByIdAsync`, 404 si no existe/borrado) → si `IsClosed` → `JobAlreadyClosedException` → candidato (404) → estado: si viene, buscarlo (404) y chequear activo (400); si no viene, `GetInitialAsync` (`null` → `InitialStatusNotConfiguredException`) → `ExistsAsync(tenant, job, candidato)` ⇒ `SelectionProcessAlreadyExistsException` → `new SelectionProcess(...)` → `CreateAsync` → `candidateRepo.RecordActivityAsync` → mapear.
 
#### REC-10.4 — Api + tests
 
📁 **Creá:** `SelectionProcessesController` (`/api/v1/recruitment/selection-processes`) y sus tests. Policies: todo `RequireRecruiter`, **`DELETE` con `RequireTenantAdmin`**. `GET` lista acepta `?jobId=&candidateId=&statusId=`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `Endpoints_WithoutToken_Returns401` / `…_WithEmployeeToken_Returns403` | — | Cualquier endpoint | 401 / 403 |
| `Create_AsRecruiter_Returns201WithLocation` | Job abierto, candidato, estado. | `POST` | 201 con `Location`. |
| `Create_WithoutStatus_UsesInitialStatus` | Tenant con estado inicial sembrado. | `POST` sin estado | 201 con el estado inicial. |
| `Create_UnknownJob_Returns404` | Job inexistente. | `POST` | 404 |
| `Create_ClosedJob_Returns409` | Job cerrado. | `POST` | 409 |
| `Create_Duplicate_Returns409` | Proceso ya existente. | `POST` | 409 |
| `Create_NoInitialStatusConfigured_Returns409` | Tenant sin inicial; DTO sin estado. | `POST` | 409 |
| `Create_InvalidBody_Returns400` | Ids vacíos. | `POST` | 400 |
| `Update_Returns200WithNewLastUpdate` | Proceso. | `PUT` | 200; `lastUpdate` más nuevo. |
| `GetAll_FiltersByJobAndCandidate` | Procesos variados. | `GET ?jobId=&candidateId=` | Sólo los que coinciden. |
| `GetById_OtherTenant_Returns404` | Proceso en B. | `GET` | 404 |
| `Delete_AsRecruiter_Returns403` / `Delete_AsAdmin_Returns204` | Proceso. | `DELETE` | 403 / 204 |
| `DeleteCandidateStatus_UsedByProcess_Returns409` | Estado usado. | `DELETE /candidate-process-statuses/{id}` | 409 |
 
#### REC-10.5 — Historial del candidato + regla de borrado (engancha REC-09 con REC-10)
 
📁 **Creá / tocás:**
- `MateHR.Application/Recruitment/Candidates/DTOs/SelectionProcessSummaryResponse.cs` → `ProcessId`, `JobId`, `CandidateProcessStatusId`, `Observation`, `LastUpdate` (sin nombres; el front los cruza con los catálogos).
- Tocás `CandidateResponse` (agregás `ProcessHistory`), `CandidateMapping`, `GetCandidateById`, `DeleteCandidate` y sus tests.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetCandidateById_WithProcesses_ReturnsProcessHistoryOrderedByLastUpdateDesc` | Candidato y `GetByCandidateAsync` devuelve 2 procesos. | `ExecuteAsync` | `ProcessHistory` con 2 items, el más nuevo primero. |
| `GetCandidateById_WithoutProcesses_ReturnsEmptyHistory` | Repo devuelve lista vacía. | `ExecuteAsync` | `ProcessHistory` vacío (no `null`). |
| `GetCandidateById_CallsProcessRepoWithTenantAndCandidate` | Cualquiera. | `ExecuteAsync` | `GetByCandidateAsync(A, id)` 1 vez. |
| `DeleteCandidate_WithProcesses_ThrowsEntityInUseException` | `ExistsForCandidateAsync → true`. | `ExecuteAsync` | `EntityInUseException`; `DeleteAsync` `Times.Never`. |
| `DeleteCandidate_WithoutProcesses_Deletes` | `→ false`. | `ExecuteAsync` | Borra. |
| `Api_GetCandidateById_ReturnsProcessHistory` | Candidato con 2 procesos. | `GET /candidates/{id}` | 200 con `processHistory` de 2 items. |
| `Api_DeleteCandidate_WithProcesses_Returns409` | Candidato con proceso. | `DELETE` como Admin | 409 |
 
**Listo cuando (REC-10):** [ ] 5 subtickets en verde; [ ] migración `AddSelectionProcessEntity`; [ ] el estado de proceso "en uso" no se borra; [ ] el candidato con procesos no se borra.
 
---
 
## BLOQUE 9 — REC-11 · Portal externo (postulación) + notificación
 
**Historia de usuario (épica):** Como persona externa quiero ver los jobs abiertos de una empresa y postularme **sin autenticarme**; como empresa quiero que me avise un mail, que el candidato quede cargado (marcado como externo) y que el proceso arranque en el estado inicial.
 
**Depende de:** REC-08, REC-09, REC-10, REC-12 (catálogos por defecto, para tener estado inicial), SEC-01 (recomendado).
 
**Reglas clave (revisadas en la Parte B):**
- El tenant se resuelve por **slug en la ruta** (`/api/v1/public/{tenantSlug}/…`), no por job global (D-11 revisada).
- Sólo atienden postulaciones los tenants con `Status = Active` y `RecruitmentMode` `External` o `Hybrid` (H-13). Si no, **404** (no se revela que existe).
- Sólo se ven y aceptan postulaciones a jobs **abiertos** (`IsOpen`). Cerrado o borrado = 404.
- El portal **no muestra** salario, cliente ni observaciones. Sí: id, nombre, descripción, seniority, nombre del área y subárea, fecha de apertura.
- Hay que **aceptar la política de privacidad** (D-17).
- La respuesta del apply es **igual** si el email ya existía o no (no se filtra quién está en la base).
- Si falla el mail, **no** se revierte la postulación (D-08).
 
### REC-11.1 — Domain + tests
 
📁 **Tocás:** `MateHR.Domain/Tenants/Entities/Tenant.cs` y `Tests/Domain/Users/Entities/TenantTests.cs` (sí, el archivo de tests de Tenant vive en `Domain/Users/Entities`).
Agregás una propiedad calculada `AcceptsExternalApplications` = `Status == Active` **y** `RecruitmentMode` es `External` o `Hybrid`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `AcceptsExternalApplications_ActiveAndExternal_ReturnsTrue` | Tenant `Active` + `External`. | Leer la propiedad | `true` |
| `AcceptsExternalApplications_ActiveAndHybrid_ReturnsTrue` | `Active` + `Hybrid`. | Idem | `true` |
| `AcceptsExternalApplications_ActiveAndInternal_ReturnsFalse` | `Active` + `Internal`. | Idem | `false` |
| `AcceptsExternalApplications_SuspendedOrInactive_ReturnsFalse` | `[Theory]` con `External` pero `Suspended` / `Inactive`. | Idem | `false` |
| `AcceptsExternalApplications_AfterChangeRecruitmentMode_Reflects` | Tenant `Internal` → `ChangeRecruitmentMode(External)`. | Leer | `true` |
 
Además (caracterización): `Candidate` con `isExternallyCreated: true` + `AcceptPrivacyPolicy` ya está cubierto en REC-09.1; no repitas.
 
### REC-11.2 — Infrastructure (servicio de mail) + tests
 
📁 **Creá:**
- `MateHR.Application/Common/Interfaces/IEmailService.cs` → `Task SendAsync(string to, string subject, string body, CancellationToken ct = default)` (va en `Common/Interfaces`, H-27).
- `MateHR.Infrastructure/Services/NoOpEmailService.cs` → implementa la interfaz, **loguea** que "se enviaría un mail a X" y no hace nada más.
- Registro en `Infrastructure/DependencyInjection.cs` (intercambiable más adelante por un SMTP real, REC-14).
- `Tests/Infrastructure/Services/NoOpEmailServiceTests.cs`.
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `SendAsync_ValidArguments_CompletesWithoutThrowing` | `ILogger` mock. | `SendAsync("a@b.com", "asunto", "cuerpo")` | Completa sin excepción. |
| `SendAsync_LogsRecipientAndSubject` | Idem. | `SendAsync` | Se llamó al logger con nivel `Information` (verificá con `Verify` sobre `ILogger.Log`). |
| `SendAsync_CanceledToken_DoesNotThrow` | Token cancelado. | `SendAsync` | No lanza (no hace trabajo real). |
 
Si ya existe `EmailSettings` en `MateHR.Infrastructure/Settings`, **no lo dupliques**; este ticket no lo necesita todavía.
 
### REC-11.3 — Application + tests
 
📁 **Creá** `MateHR.Application/Recruitment/Public/`:
- `DTOs/`: `GetPublicJobsRequest` (`PageNumber`, `PageSize`), `PublicJobResponse` (`Id`, `Name`, `Description`, `Seniority`, `AreaName`, `SubAreaName`, `OpenDate`), `ApplyToJobDto` (`FirstName`, `LastName`, `Dni`, `Phone`, `Email`, `LinkedInUrl?`, `Province?`, `Country?`, `Location?`, `Comments?`, `AcceptPrivacyPolicy`), `ApplyResponse` (`Message`).
- `Validators/`: `ApplyToJobDtoValidator` (mismos límites que `Candidate`; `AcceptPrivacyPolicy` debe ser `true`; `Province`/`Country` requeridos y definidos), `GetPublicJobsRequestValidator`.
- `Interfaces/`: `IGetPublicJobs`, `IGetPublicJobById`, `IApplyToJob`.
- `Queries/GetPublicJobs.cs`, `Queries/GetPublicJobById.cs`, `Commands/ApplyToJob.cs`, `Mappings/PublicJobMapping.cs`, DI y tests en `Tests/Application/Recruitment/Public/`.
 
**Nota de diseño:** los nombres de área y subárea se obtienen **una vez** (listando los catálogos del tenant con `includeInactive: true`, página de 100) y se cruzan en memoria; no hagas una consulta por job.
 
🧪 **Tests — `GetPublicJobsTests` / `GetPublicJobByIdTests`** (repos y `ITenantRepository` mockeados)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetPublicJobs_ActiveExternalTenant_ReturnsOpenJobsOnly` | Tenant `Active/External`; el repo de jobs recibe filtros `isActive=true, isClosed=false`. | `ExecuteAsync("acme", request)` | Repo llamado con `(tenantId, null, null, false, true, page, size)`; `PagedResult<PublicJobResponse>`. |
| `GetPublicJobs_ResponseHasAreaAndSubAreaNames` | Job con área/subárea conocidos. | `ExecuteAsync` | `AreaName` y `SubAreaName` completos. |
| `GetPublicJobs_ResponseDoesNotExposeSalaryClientOrObservations` | — | Revisar el tipo `PublicJobResponse` (con reflexión o armando el response) | No tiene propiedades de salario, cliente ni observaciones. |
| `GetPublicJobs_UnknownSlug_ThrowsKeyNotFoundException` | `GetTenantBySlugAsync` lanza. | `ExecuteAsync` | `KeyNotFoundException` |
| `GetPublicJobs_TenantInternalSuspendedOrInactive_ThrowsKeyNotFoundException` | `[Theory]`: `Internal`, `Suspended`, `Inactive`. | `ExecuteAsync` | `KeyNotFoundException` (no se revela el tenant); repo de jobs `Times.Never`. |
| `GetPublicJobs_InvalidPaging_ThrowsValidationException` | Página 0 / tamaño 101. | `ExecuteAsync` | `ValidationException` |
| `GetPublicJobById_OpenJob_ReturnsPublicResponse` | Job abierto del tenant. | `ExecuteAsync("acme", id)` | `PublicJobResponse`. |
| `GetPublicJobById_ClosedOrDeletedOrUnknown_ThrowsKeyNotFoundException` | `[Theory]`: cerrado, borrado (repo lanza), inexistente. | `ExecuteAsync` | `KeyNotFoundException` |
| `GetPublicJobById_TenantNotAccepting_ThrowsKeyNotFoundException` | Tenant `Internal`. | `ExecuteAsync` | `KeyNotFoundException` |
 
🧪 **Tests — `ApplyToJobTests`** (repos de tenant, jobs, candidatos, procesos y estados, más `IEmailService` y `ILogger`)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `ExecuteAsync_NewCandidate_CreatesExternalCandidateWithConsentAndProcess` | Tenant aceptando; job abierto; `FindByEmailAsync → null`; `GetInitialAsync → Postulado`; DTO válido. | `ExecuteAsync("acme", jobId, dto)` | `CandidateRepository.CreateAsync` 1 vez con `IsExternallyCreated == true` y `ConsentAcceptedAt` ≈ ahora; `SelectionProcess` creado con estado inicial y `Observation == null`. |
| `ExecuteAsync_NewCandidate_SendsEmailToTenantOwner` | Idem. | `ExecuteAsync` | `SendAsync(tenant.OwnerEmail, asunto con el nombre del job, cuerpo con nombre y mail del candidato)` 1 vez. |
| `ExecuteAsync_ExistingCandidate_DoesNotCreateCandidateAndRecordsActivity` | `FindByEmailAsync → candidato`. | `ExecuteAsync` | `CreateAsync` de candidato `Times.Never`; `RecordActivityAsync` 1 vez; el proceso se crea para ese candidato. |
| `ExecuteAsync_ExistingCandidate_ResponseIsSameShapeAsNew` | Los dos casos. | Comparar respuestas | Mismo tipo y mismo `Message` (no se filtra si el mail existía). |
| `ExecuteAsync_AlreadyAppliedToSameJob_ThrowsSelectionProcessAlreadyExistsException` | `ExistsAsync → true`. | `ExecuteAsync` | `SelectionProcessAlreadyExistsException`; `RecordActivityAsync` y `SendAsync` `Times.Never`. |
| `ExecuteAsync_EmailIsNormalizedBeforeSearching` | DTO con `"  ANA@Mail.com "`. | `ExecuteAsync` | `FindByEmailAsync` recibió el mail normalizado. |
| `ExecuteAsync_UnknownSlug_ThrowsKeyNotFoundException` | Repo de tenants lanza. | `ExecuteAsync` | `KeyNotFoundException`; nada más se llama. |
| `ExecuteAsync_TenantNotAcceptingExternal_ThrowsKeyNotFoundException` | `[Theory]`: `Internal`, `Suspended`, `Inactive`. | `ExecuteAsync` | `KeyNotFoundException` |
| `ExecuteAsync_JobClosedDeletedUnknownOrOfOtherTenant_ThrowsKeyNotFoundException` | `[Theory]`. | `ExecuteAsync` | `KeyNotFoundException`; no crea candidato ni proceso. |
| `ExecuteAsync_NoInitialStatus_ThrowsInitialStatusNotConfiguredException` | `GetInitialAsync → null`. | `ExecuteAsync` | `InitialStatusNotConfiguredException`; no crea candidato. |
| `ExecuteAsync_PrivacyPolicyNotAccepted_ThrowsValidationException` | `AcceptPrivacyPolicy=false`. | `ExecuteAsync` | `ValidationException`; nada se consulta. |
| `ExecuteAsync_InvalidDto_ThrowsValidationException` | `[Theory]`: mail inválido, DNI fuera de rango, teléfono vacío, `Province`/`Country` `null`, nombre vacío. | `ExecuteAsync` | `ValidationException` |
| `ExecuteAsync_EmailServiceThrows_StillReturnsSuccessAndLogsError` | `SendAsync` lanza. | `ExecuteAsync` | Devuelve éxito; el proceso quedó creado; se logueó un error (D-08). |
| `ExecuteAsync_DoesNotUseTenantContext` | `ITenantContext` mock sin tenant. | `ExecuteAsync` | Funciona igual (endpoint anónimo). |
 
🛠️ **`ApplyToJob`, paso a paso:**
1. Validar el DTO (incluye aceptar la política).
2. `GetTenantBySlugAsync(slug)`; si no `AcceptsExternalApplications` → `KeyNotFoundException`.
3. Traer el job (`GetByIdAsync(tenant.Id, jobId)`); si no `IsOpen` → `KeyNotFoundException`.
4. Estado inicial (`GetInitialAsync`); si es `null` → `InitialStatusNotConfiguredException`.
5. Normalizar el mail y `FindByEmailAsync`.
6. **Si existe:** `ExistsAsync(job, candidato)` ⇒ `SelectionProcessAlreadyExistsException` (antes de registrar nada) → `RecordActivityAsync`. **Si no existe:** crear `Candidate` externo + `AcceptPrivacyPolicy(now)`.
7. Crear el `SelectionProcess` con el estado inicial.
8. Mandar el mail al `Tenant.OwnerEmail` dentro de un `try/catch`; si falla, loguear y seguir.
9. Devolver `ApplyResponse` con un mensaje fijo.
 
**Trampas**
- Pasos 6 y 7 son dos escrituras separadas: si falla la segunda queda un candidato sin proceso. Es aceptable por ahora; la solución es una unidad de trabajo (REC-19 del backlog futuro).
- Este caso de uso **no** usa `ITenantContext` (el endpoint es anónimo): el tenant sale del slug.
 
### REC-11.4 — Api + tests
 
📁 **Creá:** `MateHR.Api/Controllers/v1/Public/PublicJobsController.cs` (`[AllowAnonymous]`, ruta `api/v1/public/{tenantSlug}/jobs`) y `Tests/Api/Controllers/v1/Public/PublicJobsControllerTests.cs`.
 
| Método | Ruta | Respuesta |
|---|---|---|
| GET | `/api/v1/public/{tenantSlug}/jobs?pageNumber=&pageSize=` | 200 `PagedResult<PublicJobResponse>` |
| GET | `/api/v1/public/{tenantSlug}/jobs/{id}` | 200 / 404 |
| POST | `/api/v1/public/{tenantSlug}/jobs/{id}/apply` | 201 `ApplyResponse` |
 
🧪 **Tests** (sembrá un tenant `External` con slug conocido y sus catálogos; el cliente es **anónimo**)
 
| Test | Qué necesitás | Qué hacés | Qué tiene que dar |
|---|---|---|---|
| `GetJobs_Anonymous_Returns200WithOnlyOpenJobsOfThatTenant` | Tenant A con 1 abierto, 1 cerrado, 1 borrado; tenant B con 1 abierto. | `GET /public/{slugA}/jobs` | 200 con **sólo** el abierto de A. |
| `GetJobs_ResponseHasNoSalaryClientOrObservations` | Job con salario y cliente. | `GET` | El JSON no contiene esos campos. |
| `GetJobs_TenantInternalMode_Returns404` | Tenant `Internal`. | `GET` | 404 |
| `GetJobs_TenantSuspended_Returns404` | Tenant `Suspended`. | `GET` | 404 |
| `GetJobs_UnknownSlug_Returns404` | — | `GET` | 404 |
| `GetJobById_OpenJob_Returns200` | Job abierto. | `GET /{id}` | 200 |
| `GetJobById_ClosedDeletedOrOfOtherTenant_Returns404` | `[Theory]`. | `GET /{id}` | 404 |
| `Apply_NewCandidate_Returns201AndCreatesExternalCandidateAndProcess` | Job abierto; tenant con estado inicial; body válido. | `POST /apply` sin token | 201; después, como Admin, `GET /candidates?search=` muestra al candidato con `isExternallyCreated:true` y su proceso en el estado inicial. |
| `Apply_ExistingCandidate_Returns201AndDoesNotDuplicate` | Candidato con ese mail ya cargado. | `POST /apply` | **201** (igual que uno nuevo); sigue habiendo un solo candidato con ese mail. |
| `Apply_SameJobTwice_Returns409` | Postulación previa. | `POST /apply` otra vez | 409 |
| `Apply_ClosedOrDeletedJob_Returns404` | Job cerrado / borrado. | `POST` | 404 |
| `Apply_TenantInternalMode_Returns404` | Tenant `Internal`. | `POST` | 404 |
| `Apply_NoInitialStatus_Returns409` | Tenant sin estado inicial. | `POST` | 409 |
| `Apply_PrivacyNotAccepted_Returns400` | `acceptPrivacyPolicy:false`. | `POST` | 400 |
| `Apply_InvalidBody_Returns400WithErrors` | Mail inválido, DNI inválido, provincia faltante. | `POST` | 400 con errores por campo. |
| `Apply_EmailServiceFails_StillReturns201` | Reemplazás `IEmailService` por un fake que lanza (con `WithWebHostBuilder(...ConfigureServices...)`). | `POST` | 201; el candidato y el proceso existen. |
| `Apply_DoesNotRequireAuthentication` | Sin token y sin cookies. | `POST` | No es 401. |
 
🛠️ **Controller:** sólo llama a los 3 casos de uso y devuelve `Ok` / `CreatedAtAction` (para el apply podés devolver `StatusCode(201, response)`; no hay recurso público al cual apuntar con `Location`). Nada de lógica.
 
**Notas (para el equipo, no bloquean):** CORS ya permite los orígenes del front. **No hay rate limit ni captcha todavía** (REC-14): este endpoint anónimo escribe en la base, así que **no lo publiques en internet** hasta resolverlo.
 
**Listo cuando (REC-11):** [ ] 4 subtickets en verde; [ ] un tenant `Internal` o suspendido no recibe postulaciones; [ ] el apply responde igual exista o no el mail; [ ] suite completa.
 
---
 
## BLOQUE 10 — Backlog futuro (no hacer todavía; cargar en Asana como "Ideas")
 
| ID | Qué | Por qué existe | Depende de |
|---|---|---|---|
| DET-02 | Forzar cambio de contraseña en el próximo login (`MustChangePassword`) | Hoy el Admin resetea con una clave que conoce | DET-01 |
| DET-03 | "Olvidé mi contraseña" por autoservicio (token de un solo uso con vencimiento) | Quitar al Admin del medio | DET-04 |
| DET-04 | Mails transaccionales (reset, alta de usuario) con plantillas | Base para DET-03 | REC-14 |
| DET-05 | Cambiar la **propia** contraseña pidiendo la actual (`PUT …/me/password`) | H-18 | DET-01 |
| DET-06 | Paginar `GET /api/v1/users` | H-24 | DET-01.5 |
| EMP-10 | **Ficha de empleado** (legajo, ingreso, área…) del módulo `Employees`, enlazada al usuario `Employee` | Q-01 | EMP-01 |
| TECH-01 | Refactor "usuarios de tenant por rol" genérico (Recruiter/Employee comparten casos de uso) | Regla de tres, cuando aparezca el tercer rol | EMP-01 |
| TECH-02 | Renombrar archivos de tests inconsistentes (`JobstatusTest.cs`…) | H-25 | — |
| REC-13 | Subir y guardar el **CV** del candidato (storage) | El apply real lo necesita | REC-11 |
| REC-14 | Anti-spam del apply (rate limit + captcha/honeypot) y **SMTP real** para `IEmailService` | Endpoint anónimo que escribe | REC-11 |
| REC-15 | Conectar el candidato con el **paso del pipeline** del job (`JobStep`) además del estado | Q-03 / H-23 | REC-10 |
| REC-16 | **Historial de cambios de estado** de un proceso (quién y cuándo) + nombres en el historial del candidato | Auditoría | REC-10 |
| REC-17 | **Reabrir** un job cerrado | D-14 lo hace posible | REC-08 |
| REC-18 | Concurrencia optimista (`RowVersion`) en `Job` y `SelectionProcess` | Dos recruiters editando a la vez | REC-08 |
| REC-19 | Unidad de trabajo (`IUnitOfWork`) para operaciones que escriben en varios repos (apply) | Evitar candidatos huérfanos | REC-11 |
| REC-20 | Moneda del salario (`Currency`) y salario opcional | D-16 | REC-08 |
 
---
 
# PARTE E — Qué hacer mañana a primera hora
 
1. **Corré la suite completa** y anotá cuántos tests pasan. Si algo está en rojo, esa es la primera tarjeta.
2. **DOC-01** (15 minutos): copiá este archivo a `Documentation/` y arreglá el link del README.
3. **DET-01.0** (media mañana): escribí los 6 tests en rojo, verificá que fallen por la razón correcta y recién ahí arreglá `UpdateProfile`.
4. **DET-01.4** (el resto del día): armá el `RecruitersController` de a un endpoint por vez, empezando por `GET` lista (los 5 tests de "roles" primero), después `POST`, `GET {id}`, `PUT`, `PATCH`.
5. Cuando termines DET-01.4, **pegame la salida de `dotnet test`** y lo revisamos juntos antes de pasar a DET-01.5.
 
> En Asana: DET-01 queda con .0 (nuevo), .4, .5 y .6 como pendientes. Cargá EMP-01, SEC-01, REC-00.5/00.6, REC-03 a REC-12 con los IDs de este documento. Cada subtarea = una tarjeta; el checklist de la tarjeta es el "Listo cuando".
 
*Fin del documento. Si algo de las decisiones 🟡 de la Parte B no te cierra, marcámelo y lo ajustamos antes de llegar al ticket que la usa.*
 