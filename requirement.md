# SplitGuru
is a splitwise kind of platform that supports adding a split info - it will have exact functionality like splitwsise

initial features i need is

1. login
2. register
3. only indivisual expe
# Splitwise-Like Expense Sharing Web Application

## Product Requirements Document (PRD) and Software Requirements Specification (SRS)

**Version:** 1.0\
**Status:** Initial development specification\
**Backend:** ASP.NET Core Web API (.NET)\
**Frontend:** Angular\
**Database:** Azure Cosmos DB\
**Notifications:** Out of scope for the initial release; may be added in
a later version.

------------------------------------------------------------------------

## 1. Project Overview

### 1.1 Purpose

Build a responsive web application that allows people to track shared
expenses, split costs among friends or group members, calculate
balances, and record repayments.

The application will provide functionality similar to the core
expense-sharing features of Splitwise. It will not process money
transfers in the initial release. Users will record payments that they
make outside the application.

### 1.2 Goals

-   Allow users to create accounts and manage profiles.
-   Allow users to connect with friends.
-   Allow users to create groups and manage membership.
-   Allow users to add, edit, and view shared expenses.
-   Support multiple expense-splitting methods.
-   Calculate who owes whom.
-   Allow users to record full and partial settlements.
-   Provide clear personal and group balance summaries.
-   Provide transaction history and basic reports.
-   Maintain accurate, auditable financial records.

### 1.3 Out of Scope for Version 1

The following features are explicitly excluded from the initial release:

-   Email, SMS, push, WhatsApp, and in-app notifications.
-   Actual UPI, bank, card, or payment-gateway transfers.
-   Native Android and iOS applications.
-   Advanced AI-based spending recommendations.
-   Complex accounting integrations.
-   Automated receipt OCR.
-   Multi-currency conversion, unless added as a separately approved
    requirement.

The system should be designed so that these features can be added later
without redesigning the core expense and balance model.

------------------------------------------------------------------------

## 2. Users and Roles

### 2.1 User Types

  -----------------------------------------------------------------------
  User type                           Description
  ----------------------------------- -----------------------------------
  Registered user                     A person who has created an account

  Group owner                         The user who created a group

  Group administrator                 A member with additional
                                      group-management permissions

  Group member                        A user who participates in a group

  System administrator                An operator who manages
                                      application-level administration
  -----------------------------------------------------------------------

### 2.2 Group Permissions

  Action                              Owner          Admin         Member
  --------------------------------- ------- -------------- --------------
  View group                            Yes            Yes            Yes
  Add expense                           Yes            Yes            Yes
  Edit own expense                      Yes            Yes            Yes
  Edit another member's expense         Yes   Configurable             No
  Delete own expense                    Yes            Yes            Yes
  Delete another member's expense       Yes   Configurable             No
  Add members                           Yes            Yes   Configurable
  Remove members                        Yes            Yes             No
  Change member roles                   Yes   Configurable             No
  Archive group                         Yes   Configurable             No
  Delete group                          Yes             No             No

Permissions must be enforced by the backend. Hiding a button in Angular
is not sufficient authorization.

------------------------------------------------------------------------

## 3. Functional Requirements

Priority definitions:

-   **Must:** Required for the initial usable release.
-   **Should:** Important, but can follow the first working release.
-   **Could:** Optional enhancement.

### 3.1 Authentication and Account Management

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  AUTH-001                Users shall be able to  Must
                          register with an email  
                          address and password.   

  AUTH-002                Users shall be able to  Must
                          sign in and sign out.   

  AUTH-003                Users shall be able to  Should
                          verify their email      
                          address.                

  AUTH-004                Users shall be able to  Must
                          reset a forgotten       
                          password.               

  AUTH-005                Users shall be able to  Must
                          change their password.  

  AUTH-006                Users shall be able to  Must
                          view and update their   
                          profile.                

  AUTH-007                Users shall be able to  Could
                          upload or change a      
                          profile picture.        

  AUTH-008                Users shall be able to  Should
                          deactivate or request   
                          deletion of their       
                          account.                

  AUTH-009                The system shall        Must
                          protect authenticated   
                          endpoints from          
                          unauthorized access.    

  AUTH-010                The system shall        Must
                          support secure          
                          session/token           
                          expiration and renewal. 
  -----------------------------------------------------------------------

Profile fields should include display name, email address, optional
phone number, profile image, preferred currency, locale, and timezone.

### 3.2 Friends

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  FRIEND-001              Users shall be able to  Must
                          search for other        
                          registered users using  
                          supported identifiers   
                          such as email.          

  FRIEND-002              Users shall be able to  Must
                          send a friend request.  

  FRIEND-003              Users shall be able to  Must
                          accept or reject a      
                          friend request.         

  FRIEND-004              Users shall be able to  Must
                          view their friends      
                          list.                   

  FRIEND-005              Users shall be able to  Should
                          remove a friend.        

  FRIEND-006              Users shall be able to  Must
                          view shared expenses    
                          and balances with a     
                          friend.                 

  FRIEND-007              Users shall be able to  Must
                          create an expense       
                          involving a friend      
                          without creating a      
                          group.                  
  -----------------------------------------------------------------------

A friend relationship must have a clearly defined state, such as
Pending, Accepted, Rejected, or Removed. The backend must prevent
duplicate active requests and duplicate friend relationships.

### 3.3 Groups

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  GROUP-001               Users shall be able to  Must
                          create a group.         

  GROUP-002               A group shall have a    Must
                          name and optional       
                          description, image,     
                          category, and default   
                          currency.               

  GROUP-003               Group owners shall be   Must
                          able to add registered  
                          users.                  

  GROUP-004               The system shall        Should
                          support group           
                          invitations and         
                          acceptance.             

  GROUP-005               Authorized users shall  Must
                          be able to remove       
                          members.                

  GROUP-006               Authorized users shall  Should
                          be able to change       
                          member roles.           

  GROUP-007               Members shall be able   Must
                          to view group expenses  
                          and balances.           

  GROUP-008               Members shall be able   Must
                          to view the group's     
                          activity history.       

  GROUP-009               Owners shall be able to Should
                          archive and restore     
                          groups.                 

  GROUP-010               Members shall be able   Should
                          to leave a group        
                          subject to              
                          outstanding-balance     
                          rules.                  

  GROUP-011               The system shall        Must
                          prevent deletion of a   
                          group when deletion     
                          would destroy required  
                          financial history.      
  -----------------------------------------------------------------------

Group categories may include Trip, Home, Couple, Office, Friends, and
Other.

### 3.4 Expenses

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  EXP-001                 Authorized users shall  Must
                          be able to create an    
                          expense.                

  EXP-002                 An expense shall        Must
                          include a description,  
                          amount, currency, date, 
                          payer allocation, and   
                          participant splits.     

  EXP-003                 An expense may belong   Must
                          to a group or be shared 
                          directly between        
                          friends.                

  EXP-004                 Users shall be able to  Must
                          edit expenses they are  
                          authorized to modify.   

  EXP-005                 Users shall be able to  Must
                          delete expenses they    
                          are authorized to       
                          delete.                 

  EXP-006                 Users shall be able to  Must
                          view expense details.   

  EXP-007                 Users shall be able to  Must
                          browse and search       
                          expense history.        

  EXP-008                 Users shall be able to  Should
                          filter expenses by      
                          date, group, payer,     
                          participant, and        
                          category.               

  EXP-009                 Users shall be able to  Should
                          add an optional         
                          category and notes.     

  EXP-010                 Users shall be able to  Could
                          attach a receipt or     
                          supporting document.    

  EXP-011                 Users shall be able to  Could
                          duplicate a previous    
                          expense.                

  EXP-012                 The system shall retain Must
                          an audit trail of       
                          material expense        
                          changes.                
  -----------------------------------------------------------------------

Suggested categories: Food, Groceries, Rent, Utilities, Travel,
Transport, Hotel, Shopping, Entertainment, Healthcare, Education, and
Other.

### 3.5 Expense Splitting

The system shall support the following methods:

1.  Equal split.
2.  Exact amount split.
3.  Percentage split.
4.  Share/ratio-based split.

#### Equal split

For an expense of ₹1,000 shared equally by four people, each
participant's share is ₹250.

#### Exact split

The user enters each participant's exact share. The sum of all shares
must equal the expense total.

#### Percentage split

The user enters each participant's percentage. The total must equal
100%, subject to the application's defined precision and rounding
policy.

#### Share/ratio split

The user enters a relative share for each participant. For example, a
ratio of 2:1:1 divides ₹1,000 into ₹500, ₹250, and ₹250.

Additional rules:

-   Users must be able to include only selected group members in an
    expense.
-   The payer and participants are separate concepts. A payer does not
    have to be a participant, and a participant does not have to be a
    payer.
-   The system should support multiple payers for one expense.
-   The system must validate all split allocations before saving.
-   The system must define how fractional minor units are distributed.
-   The stored split allocations must be reproducible and must not
    depend on recalculating percentages with changing rules later.

### 3.6 Balance Calculation

The balance engine is a core domain component and should be implemented
independently of Angular screens and HTTP controllers.

For each user in a given currency:

`Net balance = Total amount paid - Total amount allocated as that user's share`

Interpretation:

-   Positive: the user should receive money.
-   Negative: the user owes money.
-   Zero: the user is settled.

Example:

  Person       Paid   Share     Net
  -------- -------- ------- -------
  A          ₹1,000    ₹500   +₹500
  B            ₹500    ₹500      ₹0
  C              ₹0    ₹500   -₹500

Requirements:

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  BAL-001                 The system shall        Must
                          calculate balances for  
                          each user in a group.   

  BAL-002                 The system shall        Must
                          calculate balances      
                          between two friends.    

  BAL-003                 The system shall        Must
                          calculate a user's      
                          overall balances across 
                          groups and direct       
                          expenses.               

  BAL-004                 The system shall        Must
                          recalculate or          
                          correctly adjust        
                          balances after an       
                          expense is created,     
                          edited, or reversed.    

  BAL-005                 The system shall        Must
                          account for full and    
                          partial settlements.    

  BAL-006                 The system shall        Must
                          provide a               
                          transaction-level       
                          explanation for each    
                          balance.                

  BAL-007                 The system should       Should
                          support debt            
                          simplification.         

  BAL-008                 The system shall keep   Must
                          currencies separate     
                          unless a defined        
                          conversion feature is   
                          enabled.                
  -----------------------------------------------------------------------

Debt simplification is optional. For example, if A owes B ₹500 and B
owes C ₹500, the application may suggest that A pays C ₹500. The
original transactions must remain available for audit and explanation.

### 3.7 Settlements

The initial version records payments made outside the application. It
does not transfer money.

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  SET-001                 A user shall be able to Must
                          record a payment to     
                          another user.           

  SET-002                 A user shall be able to Must
                          record a partial        
                          payment.                

  SET-003                 A settlement shall      Must
                          identify payer,         
                          recipient, amount,      
                          currency, date, and     
                          payment method.         

  SET-004                 Supported methods shall Must
                          include Cash, UPI, Bank 
                          Transfer, and Other.    

  SET-005                 Users shall be able to  Must
                          view settlement         
                          history.                

  SET-006                 The system shall        Must
                          prevent a settlement    
                          from reducing a balance 
                          below the allowed       
                          amount.                 

  SET-007                 The system shall define Should
                          how the recipient       
                          confirms or disputes a  
                          recorded payment.       

  SET-008                 Authorized users shall  Must
                          be able to reverse an   
                          erroneous settlement    
                          through an auditable    
                          correction.             
  -----------------------------------------------------------------------

A settlement record is not proof that a bank or UPI transfer occurred.
The UI must clearly communicate that the user is recording an externally
completed payment.

### 3.8 Dashboard

The dashboard shall show:

-   Total amount the current user is owed.
-   Total amount the current user owes.
-   Net position.
-   Recent expenses.
-   Recent settlements.
-   Active groups.
-   Balances by friend.
-   Balances by group.

The dashboard should support date-range and group filters. Amounts in
different currencies must not be added together without an explicit
conversion policy.

### 3.9 Reports and Export

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  REPORT-001              Users shall be able to  Should
                          view monthly expense    
                          summaries.              

  REPORT-002              Users shall be able to  Should
                          view category-wise      
                          expenses.               

  REPORT-003              Users shall be able to  Should
                          view group-wise         
                          spending.               

  REPORT-004              Users shall be able to  Should
                          view expenses paid by   
                          them.                   

  REPORT-005              Users shall be able to  Could
                          export filtered         
                          transactions to CSV.    

  REPORT-006              Users shall be able to  Could
                          export reports to PDF   
                          or Excel.               
  -----------------------------------------------------------------------

### 3.10 Search

Search should support expenses, groups, and friends. Search results must
only include data the authenticated user is authorized to access.

### 3.11 Administration

A minimal administration capability may include:

-   Search and view user accounts.
-   Suspend or reactivate accounts.
-   Review abuse reports if reporting is implemented.
-   Review system audit events.
-   Manage expense categories and application configuration.

Administrative access must be restricted and audited. Administrators
must not silently alter financial transactions.

------------------------------------------------------------------------

## 4. Non-Functional Requirements

### 4.1 Security

-   All traffic must use HTTPS.
-   Passwords must be stored using a secure password hashing algorithm,
    preferably through ASP.NET Core Identity or a trusted identity
    provider.
-   Authentication and authorization must be enforced by the backend.
-   Every resource lookup must verify the caller's access to that
    resource.
-   Protect against OWASP risks including injection, XSS, CSRF where
    applicable, and insecure direct object references.
-   Apply rate limits to authentication and sensitive endpoints.
-   Validate all inputs on the server.
-   Restrict file type and size if attachments are enabled.
-   Store secrets in Azure Key Vault or an equivalent managed secret
    store.
-   Do not log passwords, access tokens, or sensitive payment
    information.

### 4.2 Data Integrity

-   Store monetary values as integer minor units (for example, paise) or
    a carefully chosen fixed-precision decimal representation. Do not
    use binary floating-point for money.
-   Store an ISO currency code with every monetary amount.
-   Use deterministic rounding rules.
-   Use atomic transactional operations where supported by the chosen
    Cosmos DB partition design.
-   Use idempotency keys for create-expense and settlement operations.
-   Preserve the original financial facts needed to explain balances.
-   Ensure every correction has an audit record.
-   Make balance projections rebuildable from authoritative transaction
    data.

### 4.3 Performance and Availability

Initial targets should be validated through load testing:

-   Common read APIs: target p95 response time below 500 ms under the
    agreed test load.
-   Common write APIs: target p95 response time below 800 ms under the
    agreed test load.
-   Paginate all potentially large lists.
-   Avoid unbounded queries and cross-partition scans on high-traffic
    paths.
-   Define backup, recovery, and availability targets before production
    launch.

### 4.4 Usability and Accessibility

-   Responsive desktop, tablet, and mobile web layouts.
-   Clear validation and error messages.
-   Accessible keyboard navigation.
-   Adequate contrast and screen-reader labels.
-   Consistent currency and date formatting.
-   Confirmation before destructive actions.

------------------------------------------------------------------------

## 5. Azure Cosmos DB Data Design

Azure Cosmos DB is suitable for this application, but the data model and
partition strategy must be designed deliberately. It is not a relational
database, and relational joins and multi-document transactions should
not be assumed.

### 5.1 Suggested Containers

A possible initial container design:

  -----------------------------------------------------------------------
  Container               Example partition key   Purpose
  ----------------------- ----------------------- -----------------------
  Users                   `/id`                   User profile and
                                                  account metadata

  Friendships             `/userId`               Friend relationships
                                                  and requests

  Groups                  `/id`                   Group metadata

  GroupMembers            `/groupId`              Group membership

  Expenses                `/groupId` or           Expense records
                          `/ownerUserId`          

  Settlements             `/groupId` or           Settlement records
                          `/payerUserId`          

  UserBalanceViews        `/userId`               Read-optimized user
                                                  balance projections

  AuditEvents             `/aggregateId`          Expense, group, and
                                                  settlement audit events
  -----------------------------------------------------------------------

This is a starting point, not a final schema. The correct partition key
depends on expected query patterns, data volume, and transaction
boundaries.

### 5.2 Cosmos DB Design Rules

1.  Identify the main queries before choosing partition keys.
2.  Keep data that must be updated atomically in the same logical
    partition where possible.
3.  Use denormalized read models where they materially reduce expensive
    cross-partition queries.
4.  Store stable IDs and references rather than relying on joins.
5.  Use point reads when the item ID and partition key are known.
6.  Paginate query results using continuation tokens.
7.  Monitor request units (RUs), hot partitions, throttling, and
    cross-partition query costs.
8.  Use optimistic concurrency with `_etag` and conditional writes where
    appropriate.
9.  Do not treat a cached balance document as the only financial source
    of truth.
10. Define a reconciliation process that can rebuild balance
    projections.

### 5.3 Financial Transaction Modeling

The application should distinguish:

-   Expense: the original expense event.
-   Expense payer allocation: how much each person paid.
-   Expense split: how much each participant is responsible for.
-   Settlement: a repayment between users.
-   Balance projection: a read-optimized summary derived from the
    underlying records.
-   Audit event: a record of a material change or correction.

For each expense, preserve the payer allocations and participant shares
that were accepted when the expense was saved.

### 5.4 Cosmos DB Transaction Boundaries

Cosmos DB transactional batches are limited to items in the same logical
partition and container. Therefore:

-   Design operations so that their authoritative records can be written
    atomically within an appropriate partition where feasible.
-   If an operation spans partitions or containers, use a reliable
    workflow such as an outbox/event-driven projection process with
    idempotent handlers and reconciliation.
-   Do not assume a single ACID transaction can cover arbitrary
    documents across containers.
-   Avoid updating multiple users' balance documents as the sole record
    of a settlement. Persist the authoritative settlement first, then
    update projections safely.

### 5.5 Example Expense Document

The following is an illustrative document, not a final schema:

``` json
{
  "id": "expense-uuid",
  "groupId": "group-uuid",
  "description": "Dinner",
  "currency": "INR",
  "totalAmountMinor": 120000,
  "expenseDate": "2026-12-15",
  "createdBy": "user-a",
  "payers": [
    {
      "userId": "user-a",
      "amountMinor": 120000
    }
  ],
  "splits": [
    {
      "userId": "user-a",
      "shareMinor": 40000
    },
    {
      "userId": "user-b",
      "shareMinor": 40000
    },
    {
      "userId": "user-c",
      "shareMinor": 40000
    }
  ],
  "splitMethod": "Equal",
  "status": "Active",
  "createdAt": "2026-12-15T10:00:00Z",
  "updatedAt": "2026-12-15T10:00:00Z"
}
```

For INR, `totalAmountMinor: 120000` represents ₹1,200.00.

------------------------------------------------------------------------

## 6. Backend Requirements --- ASP.NET Core

### 6.1 Architecture

Use a modular monolith initially. Keep domain logic independent from
controllers and Cosmos DB implementation details.

Suggested logical layers:

-   API layer: controllers or minimal APIs, request/response contracts,
    authentication.
-   Application layer: use cases, validation, orchestration.
-   Domain layer: expense, split, settlement, and balance rules.
-   Infrastructure layer: Cosmos DB repositories, identity provider,
    file storage, external services.

Suggested modules:

1.  Identity and Users
2.  Friends
3.  Groups
4.  Expenses
5.  Splitting
6.  Balances
7.  Settlements
8.  Reports
9.  Administration
10. Audit

### 6.2 Backend Engineering Requirements

-   Use dependency injection.
-   Use asynchronous I/O.
-   Validate request DTOs.
-   Keep API DTOs separate from persistence documents and domain models.
-   Apply authorization policies at endpoint and resource level.
-   Use centralized exception handling and consistent error responses.
-   Use structured logging and correlation IDs.
-   Version public APIs.
-   Generate OpenAPI/Swagger documentation.
-   Use repository/query services where they add value; avoid
    unnecessary abstraction.
-   Keep balance and split calculations in independently unit-testable
    services.

### 6.3 Suggested API Endpoints

#### Authentication and users

  Method   Endpoint                      Purpose
  -------- ----------------------------- -------------------------
  POST     `/api/auth/register`          Register
  POST     `/api/auth/login`             Sign in
  POST     `/api/auth/logout`            Sign out
  POST     `/api/auth/refresh`           Renew session/token
  POST     `/api/auth/forgot-password`   Start password reset
  POST     `/api/auth/reset-password`    Complete password reset
  GET      `/api/users/me`               Get current profile
  PUT      `/api/users/me`               Update current profile

#### Friends

  Method   Endpoint                             Purpose
  -------- ------------------------------------ ----------------
  GET      `/api/friends`                       List friends
  GET      `/api/friends/search`                Search users
  POST     `/api/friend-requests`               Send request
  POST     `/api/friend-requests/{id}/accept`   Accept request
  POST     `/api/friend-requests/{id}/reject`   Reject request
  DELETE   `/api/friends/{userId}`              Remove friend

#### Groups

  Method   Endpoint                                   Purpose
  -------- ------------------------------------------ -------------------
  GET      `/api/groups`                              List groups
  POST     `/api/groups`                              Create group
  GET      `/api/groups/{groupId}`                    Group details
  PUT      `/api/groups/{groupId}`                    Update group
  POST     `/api/groups/{groupId}/members`            Add/invite member
  DELETE   `/api/groups/{groupId}/members/{userId}`   Remove member
  GET      `/api/groups/{groupId}/members`            List members
  GET      `/api/groups/{groupId}/balances`           Group balances

#### Expenses

  Method   Endpoint                              Purpose
  -------- ------------------------------------- --------------------------
  GET      `/api/expenses`                       List accessible expenses
  POST     `/api/expenses`                       Create expense
  GET      `/api/expenses/{expenseId}`           Expense details
  PUT      `/api/expenses/{expenseId}`           Update expense
  POST     `/api/expenses/{expenseId}/reverse`   Reverse/correct expense
  GET      `/api/groups/{groupId}/expenses`      List group expenses

Prefer an auditable reversal or correction workflow over physically
deleting financial records.

#### Balances and settlements

  -------------------------------------------------------------------------------------------
  Method                  Endpoint                                    Purpose
  ----------------------- ------------------------------------------- -----------------------
  GET                     `/api/balances/me`                          Current user's balances

  GET                     `/api/friends/{userId}/balance`             Balance with a friend

  GET                     `/api/groups/{groupId}/balances`            Group balances

  GET                     `/api/settlements`                          List accessible
                                                                      settlements

  POST                    `/api/settlements`                          Record settlement

  GET                     `/api/settlements/{settlementId}`           Settlement details

  POST                    `/api/settlements/{settlementId}/confirm`   Confirm settlement

  POST                    `/api/settlements/{settlementId}/dispute`   Dispute settlement
  -------------------------------------------------------------------------------------------

#### Reports

  Method   Endpoint                    Purpose
  -------- --------------------------- ----------------------
  GET      `/api/reports/summary`      Summary
  GET      `/api/reports/monthly`      Monthly report
  GET      `/api/reports/categories`   Category report
  GET      `/api/reports/export`       Export filtered data

All endpoints must enforce authorization, validate input, and return
consistent errors.

------------------------------------------------------------------------

## 7. Frontend Requirements --- Angular

### 7.1 Main Screens

1.  Registration and login.
2.  Dashboard.
3.  User profile and settings.
4.  Friends list.
5.  Friend details and shared balance.
6.  Friend request management.
7.  Groups list.
8.  Create/edit group.
9.  Group details.
10. Group member management.
11. Add expense.
12. Expense details.
13. Edit expense.
14. Expense history.
15. Balance overview.
16. Settlement recording.
17. Settlement history.
18. Reports.
19. Administration screens, if required.

### 7.2 Angular Implementation Requirements

-   Use feature-based modules or standalone components.
-   Use Angular Router with route guards for navigation convenience.
-   Use HTTP interceptors for authentication headers and common error
    handling.
-   Use reactive forms for expense and group forms.
-   Keep API services separate from components.
-   Use typed request and response interfaces.
-   Centralize currency and date formatting.
-   Use pagination for long lists.
-   Provide loading, empty, success, and error states.
-   Do not rely on route guards for backend security; the API must
    authorize every request.

### 7.3 Add Expense User Flow

1.  User chooses a group or direct friend expense.
2.  User enters description, amount, currency, and date.
3.  User selects one or more payers and specifies amounts paid by each.
4.  User selects participants.
5.  User selects the split method.
6.  User enters or reviews each participant's share.
7.  Angular displays a split preview.
8.  The user submits the expense.
9.  The backend validates the complete request and persists the
    authoritative expense data.
10. The UI refreshes the expense list and balance summary.

The backend must independently recalculate or validate the submitted
split. It must not trust client-calculated totals.

------------------------------------------------------------------------

## 8. Business Rules

  -----------------------------------------------------------------------
  ID                                  Rule
  ----------------------------------- -----------------------------------
  BR-001                              Every expense must have a positive
                                      amount.

  BR-002                              Every expense must have at least
                                      one payer.

  BR-003                              Every expense must have at least
                                      one participant.

  BR-004                              The sum of payer allocations must
                                      equal the expense total.

  BR-005                              The sum of participant shares must
                                      equal the expense total.

  BR-006                              A user may only access groups and
                                      expenses they are authorized to
                                      access.

  BR-007                              Expense edits must update the
                                      financial effect of the original
                                      expense correctly.

  BR-008                              Expense reversals must reverse the
                                      original financial effect exactly
                                      once.

  BR-009                              Settlements must identify a payer,
                                      recipient, amount, currency, and
                                      date.

  BR-010                              Settlements must not be applied
                                      more than once.

  BR-011                              Balances must be explainable from
                                      expenses, splits, payer
                                      allocations, and settlements.

  BR-012                              Balances must be calculated
                                      separately for each currency.

  BR-013                              A group must retain its historical
                                      financial records when archived.

  BR-014                              Removing a member must not erase
                                      their historical expenses or
                                      settlements.

  BR-015                              All financial corrections must be
                                      auditable.

  BR-016                              Repeated requests with the same
                                      idempotency key must not create
                                      duplicate financial records.

  BR-017                              A settlement correction must be
                                      represented by an auditable
                                      reversal or adjustment.

  BR-018                              The system must use a consistent
                                      rounding policy for every split
                                      method.
  -----------------------------------------------------------------------

------------------------------------------------------------------------

## 9. Testing Requirements

### 9.1 Unit Tests

Test at minimum:

-   Equal splits for divisible and non-divisible amounts.
-   Exact amount splits.
-   Percentage splits.
-   Ratio-based splits.
-   Multiple payers.
-   Participants who did not pay.
-   Payers who are not participants.
-   Expense edits and reversals.
-   Full and partial settlements.
-   Balance calculation.
-   Debt simplification.
-   Currency separation.
-   Rounding behavior.

### 9.2 Integration Tests

-   Registration and login.
-   Friend request lifecycle.
-   Group creation and membership.
-   Expense creation and retrieval.
-   Expense modification and reversal.
-   Settlement creation and correction.
-   Cosmos DB repository behavior.
-   ETag conflict handling.
-   Idempotent request handling.
-   Authorization failures.

### 9.3 End-to-End Tests

-   Register and sign in.
-   Create a group.
-   Add members.
-   Add an expense.
-   Verify each member's share.
-   Verify balances.
-   Record a partial settlement.
-   Verify the remaining balance.
-   Record the final settlement.
-   Verify that the balance is settled.

### 9.4 Security and Performance Tests

-   Cross-user data access attempts.
-   Cross-group data access attempts.
-   Invalid and expired tokens.
-   Duplicate submissions.
-   Concurrent expense submissions.
-   Concurrent settlement submissions.
-   Large expense histories.
-   Cosmos DB throttling and RU consumption.
-   Hot partition behavior.

------------------------------------------------------------------------

## 10. Acceptance Criteria for the Initial Release

The initial release is ready for user testing when:

1.  A user can register, sign in, and manage their profile.
2.  A user can add and manage friends.
3.  A user can create a group and manage members.
4.  A user can create a direct or group expense.
5.  Equal, exact, percentage, and ratio splits work correctly.
6.  Multiple payers are supported.
7.  The application calculates balances correctly.
8.  A user can record a full or partial settlement.
9.  Expense and settlement history is available.
10. Unauthorized users cannot read or modify another user's data.
11. Duplicate financial requests do not create duplicate records.
12. Expense and settlement changes are auditable.
13. Balance projections can be reconciled against authoritative records.
14. The application works on desktop and mobile browsers.
15. Automated tests cover the critical financial calculations and
    workflows.

------------------------------------------------------------------------

## 11. Suggested Development Phases

### Phase 1 --- Foundation

-   Create Angular application structure.
-   Create ASP.NET Core API structure.
-   Configure Cosmos DB.
-   Implement authentication.
-   Implement user profile.
-   Establish logging, validation, error handling, and API
    documentation.

### Phase 2 --- Friends and Groups

-   Friend search and requests.
-   Friend relationships.
-   Group creation.
-   Group membership.
-   Group permissions.

### Phase 3 --- Expenses and Splits

-   Expense creation.
-   Multiple payers.
-   Participant selection.
-   Equal split.
-   Exact split.
-   Percentage split.
-   Ratio-based split.
-   Expense history.
-   Expense edit and reversal.

### Phase 4 --- Balance Engine

-   Domain-level split calculator.
-   Balance calculation.
-   Friend-wise balance.
-   Group-wise balance.
-   Overall balance.
-   Balance explanation.
-   Reconciliation.

### Phase 5 --- Settlements

-   Record payment.
-   Partial settlement.
-   Settlement history.
-   Confirmation/dispute workflow.
-   Settlement correction.

### Phase 6 --- Dashboard and Reports

-   Dashboard summaries.
-   Filters and search.
-   Monthly reports.
-   Category reports.
-   CSV export.

### Phase 7 --- Hardening and Release

-   Security review.
-   Performance and RU testing.
-   Backup and recovery validation.
-   Monitoring and alerting.
-   Accessibility review.
-   Production deployment.

------------------------------------------------------------------------

## 12. Features Deferred to Later Versions

These are intentionally excluded from the initial release:

-   Notification system.
-   Email and push notifications.
-   Actual UPI/payment gateway integration.
-   Recurring expenses.
-   Multi-currency conversion and exchange-rate management.
-   Receipt OCR.
-   Advanced analytics.
-   Native mobile apps.
-   AI expense categorization and recommendations.
-   Advanced dispute management.

The data model should not prevent these additions, but they should not
delay the first release.

------------------------------------------------------------------------

## 13. Important Implementation Decisions to Finalize

Before implementation, the following decisions must be made:

1.  **Authentication:** ASP.NET Core Identity, Microsoft Entra External
    ID, or another identity provider?
2.  **Currency:** INR only for the first release, or multiple currencies
    from day one?
3.  **Group visibility:** Can all group members see every group expense,
    or can expenses be private to selected participants?
4.  **Expense editing:** Can an administrator edit any expense, or only
    its creator?
5.  **Settlement confirmation:** Is a recorded payment immediately
    applied, or does the recipient need to confirm it?
6.  **Debt simplification:** Should the application automatically
    simplify debts or only suggest simplified payments?
7.  **Cosmos DB partitioning:** Which queries and financial operations
    must be atomic, and what partition strategy best supports them?
8.  **Financial history:** Should corrections use reversal records
    rather than physical deletion? Recommended: yes.
9.  **User removal:** What happens to outstanding balances when a user
    leaves a group or deletes an account?
10. **Deployment:** Which Azure hosting, monitoring, and backup services
    will be used?

------------------------------------------------------------------------

## 14. Architecture Guidance and Key Risks

### 14.1 Use a Modular Monolith

For the initial product, use one ASP.NET Core application organized into
business modules. Avoid microservices until there is a demonstrated
scaling or team-ownership need.

### 14.2 Treat Financial Records as the Source of Truth

Do not make a mutable `UserBalance` document the only record of what
someone owes.

Persist the underlying expense, payer allocations, participant splits,
and settlement records. Balance documents can be projections optimized
for reads and should be rebuildable.

### 14.3 Cosmos DB Requires Intentional Partition Design

The most important technical risk in the proposed infrastructure is
cross-partition financial consistency.

Cosmos DB does not provide arbitrary relational transactions across
multiple containers and partitions. Design the partition key around the
operations that must be atomic. For workflows spanning partitions, use
idempotent processing, an outbox or durable event workflow, and
reconciliation.

### 14.4 Keep the Calculation Engine Independent

Implement splitting and balance calculations as ordinary .NET domain
services that can be tested without Angular, HTTP, or Cosmos DB.

### 14.5 AI-Assisted Development

If AI tools are used to generate most of the application:

-   Treat generated code as a draft, not as verified implementation.
-   Maintain this document as the source of truth.
-   Ask AI to implement one requirement or user story at a time.
-   Require unit tests for every financial calculation.
-   Review authorization and data-access code manually.
-   Do not allow AI-generated code to invent financial rules.
-   Run the full test suite after each meaningful change.
-   Review Cosmos DB partitioning, concurrency, and RU usage before
    production.
-   Keep secrets and production credentials out of AI prompts.
-   Require code review for changes to expense, balance, and settlement
    logic.

------------------------------------------------------------------------

**End of document**

i have choosen angular as a frontend and .net as a backend service for a database we use Azure Cosmos DB for database