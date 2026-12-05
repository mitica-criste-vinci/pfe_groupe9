# Backend routes

| Current route                                       | Controller           | Purpose                                                                                         |
| --------------------------------------------------- | -------------------- | ----------------------------------------------------------------------------------------------- |
| `GET /api/activities`                               | ActivitiesController | List activities.                                                                                |
| `GET /api/sessions`                                 | SessionsController   | List sessions. Optional filters are `activityId`, `startDateInclusive`, and `endDateExclusive`. |
| `GET /api/sessions/{activityId}`                    | SessionsController   | List sessions for one activity.                                                                 |
| `GET /api/sessions/details/{sessionId}`             | SessionsController   | Get one session by ID.                                                                          |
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
| `POST /api/admin/subscriptions/{subscriptionId}/extend` | AdminClientsController | Extend a subscription by `days` (1 to 365). Moves `ExpiresAtUtc` only; credits unchanged.  |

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
