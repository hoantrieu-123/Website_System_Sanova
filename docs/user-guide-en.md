# SANOVA Warehouse — user guide (v1)

For **warehouse staff** and **team leaders**. Switch language in *Account → Language* (Tiếng Việt / English).

Sections 3–7 are for warehouse staff. By default team leaders do not create or send receipts on behalf of staff (decision D01); team leaders use sections 8–9.

## 1. Key rules

* **A receipt changes stock only after the server confirms it** (status *Synced*). *Waiting to sync* receipts are still only on your phone. Figures marked "projected" include them.
* **Awaiting verification** is not an error. The app does not yet know whether the server received the receipt, and it checks before sending again. Nothing is ever sent twice.
* You can work offline: create receipts, save them, and look up downloaded data. When you are back online, open the **Sync** tab and send.
* **Sync everything before the end of your shift.** Team leaders cannot see receipts that are still on your phone.

## 2. Sign-in and PIN

1. First time: enter *Username* and *Password* while online, then choose the warehouse if you have more than one.
2. Set an **offline PIN** (6–8 digits) when the Home screen suggests it. The PIN only opens the app on this phone when offline.
3. Five wrong PINs lock the app for 5 minutes. When offline access expires, sign in with your password while online. Your receipts are kept.
4. Do not share accounts. Each person sees only their own receipts on the phone.

## 3. Inbound

1. *Home → Inbound.*
2. Choose the **Product**, or tap **Scan the first box label**. The app treats the code, product and date on old labels as suggestions; check the "Batch received date".
3. Fill in *Batch received date*, *Shelved date*, *Number of boxes* and *First box code*. The app calculates the *Last box code* (e.g. LA040 + 4 boxes → LA043).
4. Choose **Shelf → Tier**. Shelves or tiers without room for the box count, or that do not allow the product, are greyed out with the reason shown. Choose tier **All tiers** to place the boxes from tier 1 upwards (a tier fills before the next one is used).
5. Check *Pack size (PCS/box)*, add an *Inbound reason* if needed (optional), look at the **Preview**, then tap **Generate lines**.
6. On the review screen, tap a line to change its **Actual PCS** for a partial box. Use **Add loose box** for a partial box outside the range, and **Add group** for another product or code range.
7. Tap **Save inbound**. The receipt becomes *Waiting to sync*.

## 4. Issue

1. *Home → Issue.*
2. Tick the boxes to issue, or tap the scan icon to **scan multiple boxes**. Only boxes on a shelf that are not in another pending receipt are accepted.
3. Tap **Continue**, then choose the *Receiving department* (e.g. Pre-Packing), *Issue date* and *Issue reason*.
4. Tap **Review**, then **Save issue**. Whole boxes are issued with each box's actual PCS.

## 5. Transfer

1. *Home → Transfer.* Choose the **Source location**, then pick or scan boxes there.
2. Tap **Choose destination**. The list shows free slots. You can also **Scan location** from a shelf label.
3. Enter the *Transfer reason*, check "current → projected" slots for source and destination, then tap **Save transfer**.

## 6. Return

1. *Home → Return.* Choose the *Returning department*, *Return date* and *Return reason*, and tick the **quality confirmation**.
2. Enter or scan the **issued box code**. The app finds the issue lines itself; if there are several original issues, pick the right one. The app shows the *Returnable* PCS.
3. Choose the type:
   * **Full box**: return all issued PCS to the **original box**.
   * **Loose**: enter the PCS, then choose the receiving box:
     * *Original box*: only if it is no longer on a shelf.
     * *Merge into a box on a shelf*: same product and batch, no extra slot.
     * *New box*: a new code with the product prefix; uses 1 slot.
4. Choose the *Receiving shelf → tier* (a merge uses that box's location). The **Box details** card updates as you type. One box per return receipt.
5. Tap **Check**; missing fields are flagged and the error clears as soon as the field is fixed. Then **Save return**.

## 7. Sync

* The **Sync** tab has two lists: *Waiting* and *Needs action*.
* Tick receipts, then tap **Send now** (needs a connection) or **Send when online** (sent automatically once connected).
* If a receipt depends on another one (e.g. issuing a box you just received offline), the app offers to **Include them**.
* **Needs action** means the server did not apply the receipt and stock is unchanged. Open it to read the *Error details* and the suggested fix, then tap **Create replacement**.
* **Awaiting verification**: tap **Verify with server** when online. If the receipt should no longer apply, tap **Cancel receipt**. The app shows the server's actual result.
* A saved receipt that was **never sent** can be **Reverted to draft** for editing.

## 8. Lookup, history, notifications

* **Lookup**: search a box code, location or product, or scan a box. Screens always show when the data was downloaded.
* **History**: staff see their own receipts; team leaders see the whole warehouse. Filter by date, type, status, product or creator.
* **Notifications** (bell icon): receipt progress, such as synced or rejected. Notifications refresh when the app opens or syncs; there are no push notifications in this version.

## 9. Team leaders

* **Shelves** (online only): add or edit shelves, add tiers, and set *capacity (boxes)* and *allowed products*. Capacity cannot drop below the current boxes, and a shelf with stock cannot be deactivated.
* **Location label**: open a tier, tap the QR icon, then **Share / print label** to send the label image to a printing app.
* **Shelf stock report**: choose dates and a product. *Insufficient data* means the range is before the ledger start date; it is not zero. Tap a row to see the source receipts.
* **Reconciliation**: choose the scope, then **Run reconciliation**. Open *Mismatch* or *Insufficient data* items to record cause and resolution. Saving stores notes only and **does not change stock**; correct stock with a receipt.
* **Rejected receipts**: receipts the server rejected without a replacement. Follow up with the creator.

## 10. Troubleshooting

| You see | Do this |
|---|---|
| "Offline" | Keep working; send when online. |
| "Sign-in required" | Sign in with the same account when online; receipts are kept. |
| "Incorrect username or password." | Check again; passwords are case-sensitive. Five wrong attempts in a row lock sign-in for 5 minutes. Forgot your password: ask the system administrator to reset it, then sign in again on each phone. Receipts on the phone are kept. |
| "Box … is not in the downloaded data" | Connect to download new data; if it is still missing, tell your team leader. |
| *Needs action* receipt | Read the error and create a replacement. Do not create a duplicate receipt. |
| Camera does not scan | Turn on the light, hold the phone 15–25 cm from the label, or tap **Enter manually**. |
