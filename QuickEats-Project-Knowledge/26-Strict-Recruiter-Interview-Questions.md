# QuickEats — Strict Technical Recruiter & Hiring Manager Question Bank

> **Target Profile:** Fresher / Junior .NET Developer & .NET Full-Stack Developer  
> **Format:** Direct, challenging, and probing questions designed to test whether the candidate truly built, understood, and debugged the project end-to-end.

---

## 1. High-Level Architecture & .NET Core Fundamentals

1. "Why did you choose a 3-tier architecture with separate Controllers, Services, and Repositories instead of Vertical Slice Architecture or Minimal APIs?"
2. "In your `Program.cs`, why are your repositories and services registered as `Scoped` rather than `Transient` or `Singleton`? What would break if `AppDbContext` was registered as `Singleton`?"
3. "Can you explain the exact lifecycle of an HTTP request entering your ASP.NET Core API until the JSON response reaches the browser?"
4. "Why did you inject `IUserService` into `UserController` instead of directly calling `IUserRepository`? What is the practical danger of letting controllers call repositories directly?"
5. "What is Dependency Inversion Principle, and how does your backend demonstrate it with interfaces like `IOrderService` and `IOrderRepository`?"
6. "How does ASP.NET Core's built-in DI container resolve dependencies with circular references, and did you encounter any in QuickEats?"
7. "Why did you extract database initialization into `DatabaseSeeder.cs` instead of letting `Program.cs` execute it inline?"
8. "What happens if two users send a request to `DatabaseSeeder.SeedAsync` concurrently during startup?"
9. "How does your backend handle environment-specific configuration between `appsettings.Development.json` and production?"
10. "If I ask you to replace SQL Server with PostgreSQL tomorrow, how many layers in your backend need modification?"

---

## 2. Authentication, Authorization & Application Security

11. "Walk me through how your JWT token is generated during login. What claims do you embed in the payload, and why?"
12. "Why do you store `ClaimTypes.NameIdentifier` and `ClaimTypes.Role` in the token, and how does `[Authorize(Roles = "Owner")]` read them?"
13. "Where is the JWT signing secret stored, and how does your API prevent booting up if the key is missing or under 32 characters?"
14. "What hashing algorithm did you use for user passwords, and why is plain SHA-256 or MD5 unacceptable for storing passwords?"
15. "How do you protect against Insecure Direct Object References (IDOR)? For example, what stops Customer A from viewing Customer B's order by calling `GET /api/Order/15`?"
16. "In `OrderController.GetByIdAsync()`, explain the exact permission logic you wrote to allow an Admin, Customer, Owner, and Delivery Partner to access an order."
17. "How does your API prevent Cross-Origin Resource Sharing (CORS) attacks, and which origins are allowed to call your backend?"
18. "If an attacker steals a user's JWT from `localStorage`, how can they abuse it, and how would you implement token revocation or refresh tokens?"
19. "Did you implement rate limiting on your login and registration endpoints to prevent brute-force credential stuffing?"
20. "Why do you return DTOs (`UserResponseDto`) instead of returning the `User` entity model directly from your controllers?"

---

## 3. Critical Business Logic & Pricing Integrity

21. "If a malicious user opens DevTools and edits the HTTP POST payload to send `TotalAmount: 1`, how does your `OrderService.CreateAsync()` prevent price tampering?"
22. "Where are menu prices fetched during order placement: from the client payload or from the database?"
23. "What happens if a customer places an order containing items from two different restaurants in the same cart?"
24. "How does your system validate coupon codes? What checks are executed before a coupon discount is applied?"
25. "What prevents a customer from using an expired coupon or applying a ₹100 discount coupon to a ₹50 order?"
26. "How do you prevent negative order totals when a discount exceeds the food item total?"
27. "How do you calculate taxes (GST 5%), platform fee (₹10), and restaurant delivery fees? Where is the free delivery threshold evaluated?"
28. "Why is financial calculation done using `decimal` in C# rather than `double` or `float`?"
29. "How does `MidpointRounding.AwayFromZero` work, and why is it important in billing calculations?"
30. "What happens if a restaurant owner changes an item price from ₹200 to ₹300 while a customer is actively on the payment page?"

---

## 4. Entity Framework Core & SQL Database Design

31. "In `UserRepository.GetDeliveryPartnersSummaryAsync()`, why did you use `.Select()` query projection instead of fetching all users with `GetAllAsync()`?"
32. "What is the N+1 query problem in Entity Framework Core, and how did you avoid it in your delivery and order queries?"
33. "Why do you use `.AsNoTracking()` in read-only queries? What performance and memory difference does it make?"
34. "Explain the relationship between `User`, `Restaurant`, `Order`, `OrderItem`, and `OrderDelivery` in your schema."
35. "Why is `OnDelete(DeleteBehavior.Restrict)` configured on `Restaurant.OwnerId` and `OrderDelivery.DeliveryPartnerId` instead of `Cascade`?"
36. "What SQL column type and decimal precision did you define for currency fields in `AppDbContext`?"
37. "How do EF Core migrations work, and how do you apply migrations to a remote production database on Somee without losing data?"
38. "What indexes exist on your database tables, and which queries benefit from them the most?"
39. "How do you ensure data integrity if an order creation succeeds but creating the corresponding order items fails midway?"
40. "Why is `ProfileImageUrl` configured as nullable (`string?`) across your entity models and DTOs?"

---

## 5. Order State Machine & Delivery Lifecycle

41. "What are the exact stages of the QuickEats order lifecycle from creation to completion?"
42. "Who is allowed to transition an order from `Pending` to `Confirmed`? Can an Owner confirm another owner's restaurant order?"
43. "Can a Customer cancel an order after the restaurant has set its status to `Preparing` or `Ready for Pickup`? Why or why not?"
44. "What is the role of `AdminOrderOverride`, and why does it require a mandatory reason in the audit log?"
45. "How does the Delivery Partner accept, pick up, and deliver an order? Which endpoint updates `OrderDelivery` status?"
46. "How are delivery timestamps (`AssignedAt`, `PickedUpAt`, `DeliveredAt`) tracked, and how do you calculate delivery duration?"
47. "If an order is cancelled, what happens to the associated delivery record and the delivery partner's active task count?"
48. "How does the customer track order status in real time on the frontend?"
49. "Why did you choose HTTP polling over WebSockets/SignalR for order status updates in this version?"
50. "What race condition could occur if two delivery partners attempt to accept the same order simultaneously?"

---

## 6. Error Handling, Logging & API Design

51. "Walk me through how `ExceptionMiddleware` catches unhandled exceptions. What HTTP status code and response payload does it return to the client?"
52. "Why is returning a custom JSON error response better than letting ASP.NET Core return default HTML error pages?"
53. "How do you distinguish between a client-side error (400 Bad Request, 404 Not Found, 409 Conflict) and a server error (500 Internal Server Error) in your service layer?"
54. "Why do you throw domain-specific exceptions like `NotFoundException` and `BadRequestException` instead of generic `System.Exception`?"
55. "How is logging implemented across the application, and what security measures ensure sensitive data (passwords, tokens) is never logged?"
56. "What REST guidelines did you follow when designing your endpoints (`GET`, `POST`, `PUT`, `PATCH`, `DELETE`)?"
57. "Why is status toggling mapped to `PATCH /api/User/{id}/toggle-status` rather than `POST` or `PUT`?"
58. "How are validation attributes like `[Required]`, `[Range]`, `[Phone]`, and `[StringLength]` validated before reaching your controller actions?"
59. "What happens if a client passes a non-numeric string to an endpoint expecting an `int id`?"
60. "How does Swagger/OpenAPI read XML documentation comments from your C# controllers?"

---

## 7. Angular Frontend Architecture & TypeScript

61. "Why did you use Angular Standalone Components instead of traditional `NgModule`-based architecture?"
62. "How do Angular Signals work in your `CartService`, and how do they differ from RxJS `BehaviorSubject`?"
63. "How does your `AuthInterceptor` intercept HTTP requests, and how does it inject the `Authorization: Bearer <token>` header?"
64. "What happens in your frontend when an API call returns a `401 Unauthorized` status code?"
65. "How do Angular Route Guards (`authGuard`) protect customer, owner, and admin dashboard routes from unauthenticated access?"
66. "Why did you replace `Observable<any>` with strongly typed interfaces (`CreateOrderDto`, `OrderActionResponse`) in `OrderService`?"
67. "How does your frontend prevent memory leaks when subscribing to Observables in components?"
68. "What was the cause of UTF-8 mojibake (`â‚¹`, `â†“`) in your frontend source files, and how was it permanently resolved?"
69. "How does the checkout page share order and address state with the payment page without using URL query parameters?"
70. "How is production environment configuration managed between `environment.ts` and `environment.prod.ts`?"

---

## 8. Automated Testing & Quality Assurance

71. "What is the difference between unit testing, integration testing, and end-to-end testing? Which ones did you implement in QuickEats?"
72. "How many unit tests do you have in your backend and frontend test suites, and what is your current pass rate?"
73. "Why did you use Moq to mock repository interfaces (`IMenuRepository`, `IOrderRepository`) instead of running tests against an in-memory database?"
74. "Walk me through how `OrderServiceTests.CreateAsync_IgnoresClientProvidedTotalAmount_CalculatesServerSideTotal` asserts pricing security."
75. "How do you test asynchronous methods returning `Task<T>` in xUnit using `await`?"
76. "In `PasswordHasherTests`, how do you verify that two different hashes generated for the same password both validate successfully with BCrypt?"
77. "How did you configure Vitest and `provideHttpClientTesting()` to test Angular standalone services without making real HTTP network requests?"
78. "What edge cases did you test for coupon validation (`expired`, `inactive`, `minimum order not met`)?"
79. "What is code coverage, and which critical business services in your project have the highest coverage?"
80. "If a test fails during `dotnet test`, how do you isolate whether the bug is in the test setup or the production service?"

---

## 9. Deployment, Hosting & DevOps

81. "Where is your backend deployed, and what hosting architecture does Somee use for ASP.NET Core applications?"
82. "Where is your Angular frontend hosted, and how does Netlify handle single-page application (SPA) routing with `_redirects`?"
83. "Why did you disable HTTPS redirection (`UseHttpsRedirection()`) specifically in production on Somee Free hosting?"
84. "What role does `web.config` play when deploying an ASP.NET Core application to IIS?"
85. "How are production connection strings and secrets kept out of public GitHub repositories?"
86. "How did you configure Swagger UI so that it remains accessible on the live Somee deployment for testing?"
87. "What happens when you run `ng build --configuration production`, and what optimizations does Angular CLI perform on the bundle?"
88. "How do you monitor runtime errors or database connection drops on the live deployment?"
89. "If your live backend database runs out of storage on free hosting, what cleanup strategy does your application have?"
90. "What would a proper CI/CD pipeline using GitHub Actions look like for this project?"

---

## 10. Senior Interview Grilling & "Did You Actually Build This?" Probe Questions

91. "What was the single hardest bug you personally encountered and solved in this project?"
92. "If 10,000 customers place an order at the exact same second during lunch hour, what is the first component of your system that will crash or bottleneck?"
93. "If you could re-architect QuickEats from scratch today, what three design decisions would you do differently?"
94. "Why did you choose SQL Server with EF Core over MongoDB or DynamoDB for a food delivery platform?"
95. "How would you implement live GPS rider tracking on a map if we gave you two weeks to add it?"
96. "Why should our company hire you as a fresher over someone who has 1 year of experience at an agency?"
97. "Explain the difference between `IEnumerable<T>`, `ICollection<T>`, `IList<T>`, and `IQueryable<T>` using examples from your repository code."
98. "In C#, what is the difference between `Task.WhenAll` and sequential `await` calls, and where could `Task.WhenAll` be used in QuickEats?"
99. "Explain what happens in memory when `GC` (Garbage Collector) collects an `AppDbContext` instance after an HTTP request finishes."
100. "Show me the exact line of code in your repository where you are most proud of your engineering decision."
