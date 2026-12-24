# Olvidé mi contraseña: cómo se resuelve hoy (DET-01/REC-03)

Hoy no hay autoservicio: el reset lo hace otra persona con permisos.

## Quién resetea a quién
- **Recruiter** olvidó su clave: avisa al **Admin de su tenant**. El Admin hace
  `PUT /api/v1/recruitment/recruiters/{id}` con una `password` nueva.
- **Employee** olvidó su clave: avisa al Admin de su tenant. Mismo flujo con
  `PUT /api/v1/employees/{id}` (cuando exista EMP-01).
- **Admin** olvidó su clave: avisa al **SuperAdmin**, que hace
  `PUT /api/v1/users/{id}`.

## Qué pasa cuando se resetea
- La clave se hashea y reemplaza a la anterior.
- Se rota el SecurityStamp: se cierran todas las sesiones abiertas de esa persona.
- No hace falta mandar la password en cada edición: si no viene, no se cambia.

## Límites actuales
- No hay "forzar cambio de contraseña en el próximo login".
- No se manda ningún mail.
- No hay autoservicio ni token de recuperación.
- Quien resetea conoce la clave nueva (hay que comunicársela por un canal seguro).

## Tarjetas futuras
- DET-02: forzar cambio de contraseña en el próximo login.
- DET-03: "Olvidé mi contraseña" por autoservicio con token de un solo uso.
- DET-04: mails transaccionales.
- DET-05: cambiar la propia contraseña pidiendo la actual.