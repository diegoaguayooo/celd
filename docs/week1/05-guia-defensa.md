# Guía de defensa (Day 2)

Cada miembro debe poder contestar **todas** estas preguntas, no solo las de su parte.

## Las 4 preguntas del Day 2, en una oración

1. **¿Cómo soporta reservar, cancelar, pickup y return?** Cada caso de uso es una acción de un controller que valida la sesión, verifica el estado actual con la tabla de transiciones y guarda el cambio de estado más su History Event en un solo `SaveChanges`.
2. **¿Dónde se aplican autorización, concurrencia, transiciones e historial?** Autorización en atributos `[Authorize]` + filtro por dueño; concurrencia en un índice único parcial de la base de datos; transiciones en `ReservationTransitions`; historial en el mismo `SaveChanges` que el cambio de estado.
3. **¿Por qué este diseño y qué alternativa podría ser mejor?** Profile A es simple y probado de punta a punta; la alternativa de mover el ciclo de vida a métodos de la entidad `Reservation` reduce duplicación y la adoptaríamos si vemos lógica repetida.
4. **¿Qué está incierto o en riesgo?** El target de despliegue (Vercel no corre .NET), el environment sheet que no tenemos, y la duplicación en controllers.

## Preguntas difíciles probables

| Pregunta del profesor | Respuesta corta |
|---|---|
| ¿Por qué no basta con revisar en el código si el item está disponible? | Porque dos peticiones pueden leer "disponible" al mismo tiempo. El chequeo en código es solo para un mensaje rápido; la **base de datos** con el índice único es la que impide la segunda reserva. |
| ¿Qué es un índice único parcial? | Un índice único que solo aplica a las filas que cumplen una condición. Aquí: solo puede haber una fila por item **mientras** el estado sea `Reserved` o `CheckedOut`. Las canceladas/devueltas no cuentan, así el item se puede volver a reservar. |
| ¿Cómo prueban la concurrencia? | Prueba de integración que lanza 10 peticiones en paralelo contra PostgreSQL real (Testcontainers) y verifica exactamente 1 éxito. No con InMemory, porque no tiene índices reales. |
| ¿Qué pasa si falla el guardado a mitad? | El cambio de estado y el History Event van en el mismo `SaveChanges`, que es una transacción. Si falla, no se guarda ninguno. Lo probamos forzando una excepción con un interceptor. |
| ¿Qué pasa si dos Staff hacen pickup a la vez? | La columna `Version` es un concurrency token. El segundo `SaveChanges` falla con `DbUpdateConcurrencyException` y respondemos 409 sin evento. |
| ¿Por qué 404 y no 403 para una reserva ajena? | Para no revelar que esa reserva existe (NFR-SEC-001). Está en nuestras preguntas al profesor (Q-06). |
| ¿Cómo saben quién es el usuario? | Solo por la cookie de sesión validada por el servidor. El body nunca trae `studentId` ni `role`. |
| ¿Esconder el botón en el UI no es suficiente? | No. El SRS dice que la navegación del navegador no es frontera de autorización (BR-AUT-003). El servidor rechaza aunque alguien llame el API con Postman. |
| ¿Por qué no guardan `IsAvailable` en el item? | Porque sería un dato duplicado que se puede desincronizar. Se calcula: disponible = no hay reserva activa. |
| ¿Qué es CSRF y cómo lo evitan? | Un sitio malicioso que hace que tu navegador mande un POST con tu cookie. Lo evitamos con tokens Antiforgery en cada POST y `SameSite=Lax`. |
| ¿Por qué Vercel si el SRS dice Azure? | Vercel solo sirve el frontend; el API va en otro host porque Vercel no corre .NET. Es una propuesta que el profesor debe aprobar (Q-01); si no, usamos Azure. |
| ¿Cuál es la debilidad de Profile A? | Controllers largos y lógica parecida en cancel/pickup/return. Lo mitigamos con una tabla de transiciones compartida y lo revisamos en Day 3. |
