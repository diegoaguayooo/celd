-- Monitoreo de abuso de reservas (feedback del Day 6). SOLO LECTURA: no cambia nada ni aplica reglas nuevas,
-- así que no modifica el SRS v1.1.1. Sirve para decidir con datos si activar CR-01 (cupo) o CR-02 (vencimiento).
--
-- Uso (producción, con la URI del Session pooler en una variable que no se imprime):
--   psql "$CELD_PROD_DB_URL" -X -f scripts/monitoreo-abuso.sql
-- No muestra nombres: cada Student aparece como las primeras 8 letras de un hash de su Id.
\pset footer off

\echo '1) Acaparamiento: Students con 3 o más reservas activas (umbral propuesto en CR-01)'
SELECT left(md5(r."StudentId"::text), 8) AS student, count(*) AS activas,
       min(r."CreatedAtUtc") AS la_mas_vieja_utc
FROM celd."Reservations" r
WHERE r."Status" IN ('Reserved', 'CheckedOut')
GROUP BY r."StudentId"
HAVING count(*) >= 3
ORDER BY activas DESC;

\echo '2) Reservar y cancelar en bucle: 5 o más cancelaciones en las últimas 24 h'
SELECT left(md5(r."StudentId"::text), 8) AS student, count(*) AS canceladas_24h
FROM celd."Reservations" r
JOIN celd."ReservationHistoryEvents" e ON e."ReservationId" = r."Id" AND e."EventType" = 'Cancelled'
WHERE e."OccurredAtUtc" > (now() AT TIME ZONE 'UTC') - interval '24 hours'
GROUP BY r."StudentId"
HAVING count(*) >= 5
ORDER BY canceladas_24h DESC;

\echo '3) No recogido: reservas Reserved de más de 48 h (plazo propuesto en CR-02)'
SELECT r."Id" AS reserva, i."AssetCode" AS item, left(md5(r."StudentId"::text), 8) AS student,
       round(extract(epoch FROM ((now() AT TIME ZONE 'UTC') - r."CreatedAtUtc")) / 3600) AS horas
FROM celd."Reservations" r
JOIN celd."EquipmentItems" i ON i."Id" = r."EquipmentItemId"
WHERE r."Status" = 'Reserved' AND r."CreatedAtUtc" < (now() AT TIME ZONE 'UTC') - interval '48 hours'
ORDER BY horas DESC;

\echo '4) Ocupación: items con reserva activa sobre el total'
SELECT count(DISTINCT r."EquipmentItemId") AS items_ocupados,
       (SELECT count(*) FROM celd."EquipmentItems") AS items_totales
FROM celd."Reservations" r
WHERE r."Status" IN ('Reserved', 'CheckedOut');
