/* ============================================================================
   Each panel on its own for the vehicle checklist
   ----------------------------------------------------------------------------
   THIS ADDS ROWS, NOT TABLES: 27 panels in cat.Panel. Nothing that
   already exists is changed or removed.

   Why: the checklist recorded "2FWS" for both front windows, "Front Doors"
   for both doors. A scratch on the left rear door was a scratch on "the
   rear doors", which is no help when the customer asks which. Now each
   side's window, door, siding and quarter glass is its own panel, and so
   are the headlights, tail lights, mirrors, hood, roof, trunk, bumpers,
   fenders and rear quarter panels.

   These are for the condition sheet only. The app keeps them off Pricing,
   Cut Sizes and every line item's panel list - the glass is still priced
   as "2FWS", "2RWS" and so on, as before.

   Checklists already recorded keep what they recorded: an old "Front Doors"
   entry stays on that checklist and colours both doors on its drawing.
   Until this script has been run, the drawing colours both sides together.

   Run it once, against each database. Running it again does nothing.
   ========================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;

SELECT 'Database: ' + DB_NAME() + ' on ' + @@SERVERNAME AS [Running against];

BEGIN TRANSACTION;

INSERT INTO cat.Panel (PanelName)
SELECT n.PanelName
FROM (VALUES
        (N'Hood'),
        (N'Front Bumper'),
        (N'Headlight Left'),
        (N'Headlight Right'),
        (N'Front Fender Left'),
        (N'Mirror Left'),
        (N'Front Window Left'),
        (N'Front Door Left'),
        (N'Rear Window Left'),
        (N'Rear Door Left'),
        (N'Siding Left'),
        (N'Qtr Window Left'),
        (N'Quarter Panel Left'),
        (N'Tail Light Left'),
        (N'Rear Bumper'),
        (N'Tail Light Right'),
        (N'Trunk'),
        (N'Quarter Panel Right'),
        (N'Qtr Window Right'),
        (N'Siding Right'),
        (N'Rear Door Right'),
        (N'Rear Window Right'),
        (N'Front Door Right'),
        (N'Front Window Right'),
        (N'Mirror Right'),
        (N'Front Fender Right'),
        (N'Roof')
     ) AS n(PanelName)
WHERE NOT EXISTS (SELECT 1 FROM cat.Panel p WHERE p.PanelName = n.PanelName);

PRINT CONCAT(@@ROWCOUNT, ' checklist panel(s) added.');

COMMIT TRANSACTION;
