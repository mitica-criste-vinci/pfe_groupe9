# Backend routes

| Current route                                       | Controller           | Purpose                                                                                         |
| --------------------------------------------------- | -------------------- | ----------------------------------------------------------------------------------------------- |
| `GET /api/activities`                               | ActivitiesController | List activities.                                                                                |
| `GET /api/sessions`                                 | SessionsController   | List sessions. Optional filters are `activityId`, `startDateInclusive`, and `endDateExclusive`. |
| `GET /api/sessions/{activityId}`                    | SessionsController   | List sessions for one activity.                                                                 |
| `GET /api/sessions/details/{sessionId}`             | SessionsController   | Get one session by ID.                                                                          |
| `GET /api/reservations/sessions/{sessionId}/options` | ReservationsController | Return the session and the signed-in client's valid subscriptions.                            |
| `POST /api/reservations`                            | ReservationsController | Reserve one place with a valid subscription or one-shot cash payment.                          |
| `GET /api/courses`                                  | CoursesController    | List hard-coded sample courses.                                                                 |
| `POST /api/auth/register`                           | AuthController       | Create an account.                                                                              |
| `POST /api/auth/login`                              | AuthController       | Sign in.                                                                                        |
| `GET /api/auth/me`                                  | AuthController       | Get the signed-in user.                                                                         |
| `GET /api/health`                                   | HealthController     | Report API and database connectivity status.                                                    |
| `GET /api/admin/ping`                               | AdminController      | Check access for the `Gestionnaire` role.                                                       |
| `GET /api/admin/sessions/{sessionId}/participants`  | AdminController      | List session participants.                                                                      |
| `POST /api/admin/sessions/{sessionId}/participants` | AdminController      | Add a participant to a session.                                                                 |
| `DELETE /api/admin/reservations/{reservationId}`    | AdminController      | Cancel a reservation. The optional `restoreCredit` flag defaults to true.                       |
| `GET /api/admin/clients`                            | AdminController      | Search clients for a session using `search` and `sessionId`.                                    |
| `GET /api/admin/clients/lookup`                     | AdminClientsController | Search clients by name or e-mail using `search` (2 characters minimum).                     |
| `GET /api/admin/clients/{userId}`                   | AdminClientsController | Get a client with all subscriptions and upcoming reservations.                              |
| `POST /api/admin/subscriptions/{subscriptionId}/extend` | AdminClientsController | Extend a subscription by `days` (1 to 365); credits unchanged. Optional `reason`/`comment` go to the journal (`Other` requires a comment). |
| `GET /api/plans`                                    | PlansController      | Public catalogue of subscription plans. Optional filter `activityId`.                           |
| `GET /api/billing/me`                               | ClientBillingController | Signed-in client: subscriptions (with computed state) and payment history.                   |
| `POST /api/billing/checkout`                        | ClientBillingController | Start an online payment for `planId`. Returns the payment page URL. 409 if a subscription for the activity is still valid. |
| `GET /api/billing/payments/{paymentId}`             | ClientBillingController | Payment status (owner or staff). Used by the desk to follow a QR payment.                  |
| `GET /api/checkout/{sessionId}`                     | CheckoutController   | Public payment page data (anonymous: the session id is the secret).                             |
| `POST /api/checkout/{sessionId}/complete`           | CheckoutController   | Fake provider only: simulates the provider webhook (`succeeded`, `instrument`).                 |
| `GET /api/desk/clients?search=`                     | DeskController       | Staff (`Etudiant`, `Gestionnaire`): search clients with their active subscriptions.             |
| `POST /api/desk/clients`                            | DeskController       | Staff: create a client account at the desk (e-mail required, same account as an online sign-up); returns a temporary password once. |
| `GET /api/desk/clients/{userId}`                    | DeskController       | Staff: a client's subscriptions and payments.                                                 |
| `POST /api/desk/sales`                              | DeskController       | Staff: cash or card payment at the desk; activates the subscription immediately.               |
| `POST /api/desk/qr-checkouts`                       | DeskController       | Staff: create a payment page for a client and show it as a QR code.                             |
| `POST /api/desk/payments/{paymentId}/cancel`        | DeskController       | Staff: cancel a pending QR payment.                                                             |
| `GET /api/desk/summary?date=`                       | DeskController       | `Gestionnaire`: daily cash summary (by method, by staff member, detail).                        |
| `GET /api/manage/catalog`                          | ManageController     | `Gestionnaire`: activities with all their plans (sold and active counts).                       |
| `POST /api/manage/activities` · `PUT /api/manage/activities/{id}` | ManageController | `Gestionnaire`: create, rename, open or close an activity.                          |
| `POST /api/manage/plans` · `PUT /api/manage/plans/{id}` | ManageController | `Gestionnaire`: create or edit a plan. A sold plan keeps its credits and validity (409).        |
| `DELETE /api/manage/plans/{id}`                     | ManageController     | `Gestionnaire`: delete a never-sold plan, otherwise withdraw it from sale.                      |
| `GET /api/manage/subscriptions?filter=&activityId=&search=` | ManageController | `Gestionnaire`: subscription board with counts (`active`, `expiring`, `lastCredit`, `exhausted`, `expired`, `all`). |
| `POST /api/manage/subscriptions/{id}/credits`       | ManageController     | `Gestionnaire`: add or remove sessions (`delta`, `reason`, `comment`), journaled.               |
| `GET /api/manage/journal?subscriptionId=&userId=&take=` | ManageController | `Gestionnaire`: subscription change journal, newest first.                                     |

## Dawid

Temporary plan for the user-facing activity pages. After implementation, update the inventory above and delete this section.

| Page needs                     | Current route                                                                   | Recommended route                            | Controller           |
| ------------------------------ | ------------------------------------------------------------------------------- | -------------------------------------------- | -------------------- |
| Activity catalog               | `GET /api/activities`                                                           | Keep current route                           | ActivitiesController |
| Activity details               | None                                                                            | `GET /api/activities/{activityId}`           | ActivitiesController |
| Recurring weekly slots         | None                                                                            | `GET /api/activities/{activityId}/schedules` | SchedulesController  |
| Dated sessions for an activity | `GET /api/sessions/{activityId}` or `GET /api/sessions?activityId={activityId}` | `GET /api/activities/{activityId}/sessions`  | SessionsController   |
| Session details                | `GET /api/sessions/details/{sessionId}`                                         | `GET /api/sessions/{sessionId}`              | SessionsController   |

Move activity-list callers to the nested sessions route before reusing `/api/sessions/{id}` for session details. The current URL interprets the ID as an activity ID.
