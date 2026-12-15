export type UserRole = 'User' | 'SystemAdmin';
export type FriendshipStatus = 'Pending' | 'Accepted' | 'Rejected' | 'Removed';
export type FriendshipDirection = 'Incoming' | 'Outgoing';
export type GroupCategory = 'Trip' | 'Home' | 'Couple' | 'Office' | 'Friends' | 'Other';
export type GroupMemberRole = 'Member' | 'Admin' | 'Owner';
export type GroupMemberStatus = 'Invited' | 'Active' | 'Left' | 'Removed';
export type ExpenseCategory =
  | 'Food'
  | 'Groceries'
  | 'Rent'
  | 'Utilities'
  | 'Travel'
  | 'Transport'
  | 'Hotel'
  | 'Shopping'
  | 'Entertainment'
  | 'Healthcare'
  | 'Education'
  | 'Other';
export type SplitMethod = 'Equal' | 'Exact' | 'Percentage' | 'Ratio';
export type ExpenseStatus = 'Active' | 'Reversed';
export type PaymentMethod = 'Cash' | 'UPI' | 'BankTransfer' | 'Other';
export type SettlementStatus = 'Recorded' | 'Confirmed' | 'Disputed' | 'Reversed';

export interface PagedResult<T> {
  items: T[];
  continuationToken?: string | null;
  hasMore: boolean;
  totalCount?: number | null;
}

export interface UserSummary {
  id: string;
  displayName: string;
  email: string;
  profileImageUrl?: string | null;
}

export interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  phoneNumber?: string | null;
  profileImageUrl?: string | null;
  preferredCurrency: string;
  locale: string;
  timezone: string;
  emailVerified: boolean;
  isActive: boolean;
  isSuspended: boolean;
  role: UserRole;
  createdAt: string;
  eTag?: string | null;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  user: UserProfile;
}

export interface ForgotPasswordResponse {
  message: string;
  resetTokenPreview?: string | null;
}

export interface Friend {
  userId: string;
  displayName: string;
  email: string;
  profileImageUrl?: string | null;
  status: FriendshipStatus;
  since: string;
}

export interface FriendRequest {
  requestId: string;
  userId: string;
  displayName: string;
  email: string;
  profileImageUrl?: string | null;
  direction: FriendshipDirection;
  status: FriendshipStatus;
  createdAt: string;
}

export interface FriendBalanceExplanation {
  sourceType: string;
  sourceId: string;
  groupId?: string | null;
  groupName?: string | null;
  date: string;
  description: string;
  currency: string;
  impactMinor: number;
}

export interface FriendCurrencyBalance {
  currency: string;
  netBalanceMinor: number;
  explanations: FriendBalanceExplanation[];
}

export interface FriendDetailBalance {
  friend: UserSummary;
  areFriends: boolean;
  balancesByCurrency: FriendCurrencyBalance[];
}

export interface GroupPermissions {
  adminCanEditAnyExpense: boolean;
  adminCanDeleteAnyExpense: boolean;
  memberCanAddMembers: boolean;
  adminCanChangeMemberRoles: boolean;
  adminCanArchiveGroup: boolean;
}

export interface GroupMember {
  userId: string;
  displayName: string;
  email: string;
  profileImageUrl?: string | null;
  role: GroupMemberRole;
  status: GroupMemberStatus;
  joinedAt: string;
}

export interface Group {
  id: string;
  name: string;
  description?: string | null;
  imageUrl?: string | null;
  category: GroupCategory;
  defaultCurrency: string;
  isArchived: boolean;
  currentUserRole: GroupMemberRole;
  activeMemberCount: number;
  createdAt: string;
  updatedAt: string;
  eTag?: string | null;
}

export interface GroupDetail {
  id: string;
  name: string;
  description?: string | null;
  imageUrl?: string | null;
  category: GroupCategory;
  defaultCurrency: string;
  createdByUserId: string;
  isArchived: boolean;
  permissions: GroupPermissions;
  currentUserRole: GroupMemberRole;
  members: GroupMember[];
  createdAt: string;
  updatedAt: string;
  eTag?: string | null;
}

export interface ExpensePayerInput {
  userId: string;
  amountMinor: number;
}

export interface ExpenseSplitInput {
  userId: string;
  exactAmountMinor?: number | null;
  percentage?: number | null;
  ratio?: number | null;
}

export interface CreateExpenseRequest {
  groupId?: string | null;
  description: string;
  totalAmountMinor: number;
  currency: string;
  expenseDate: string;
  category: ExpenseCategory;
  notes?: string | null;
  splitMethod: SplitMethod;
  payers: ExpensePayerInput[];
  splits: ExpenseSplitInput[];
  idempotencyKey?: string | null;
}

export interface UpdateExpenseRequest {
  description: string;
  totalAmountMinor: number;
  currency: string;
  expenseDate: string;
  category: ExpenseCategory;
  notes?: string | null;
  attachmentUrl?: string | null;
  attachmentFileName?: string | null;
  splitMethod: SplitMethod;
  payers: ExpensePayerInput[];
  splits: ExpenseSplitInput[];
  expectedETag?: string | null;
}

export interface ExpensePayer {
  userId: string;
  displayName: string;
  amountMinor: number;
}

export interface ExpenseSplit {
  userId: string;
  displayName: string;
  shareMinor: number;
  percentage?: number | null;
  ratio?: number | null;
}

export interface SplitPreview {
  totalAmountMinor: number;
  splitMethod: SplitMethod;
  splits: ExpenseSplit[];
}

export interface Expense {
  id: string;
  groupId?: string | null;
  groupName?: string | null;
  description: string;
  currency: string;
  totalAmountMinor: number;
  expenseDate: string;
  category: ExpenseCategory;
  notes?: string | null;
  attachmentUrl?: string | null;
  attachmentFileName?: string | null;
  createdByUserId: string;
  createdByName: string;
  splitMethod: SplitMethod;
  status: ExpenseStatus;
  payers: ExpensePayer[];
  splits: ExpenseSplit[];
  currentUserNetImpactMinor: number;
  createdAt: string;
  updatedAt: string;
  eTag?: string | null;
}

export interface AuditEvent {
  id: string;
  aggregateId: string;
  aggregateType: string;
  action: string;
  actorUserId: string;
  actorName: string;
  summary: string;
  metadataJson?: string | null;
  createdAt: string;
}

export interface ExpenseDetail {
  expense: Expense;
  auditHistory: AuditEvent[];
}

export interface Settlement {
  id: string;
  groupId?: string | null;
  groupName?: string | null;
  payerUserId: string;
  payerName: string;
  recipientUserId: string;
  recipientName: string;
  amountMinor: number;
  currency: string;
  settlementDate: string;
  paymentMethod: PaymentMethod;
  notes?: string | null;
  status: SettlementStatus;
  createdByUserId: string;
  confirmedByUserId?: string | null;
  confirmedAt?: string | null;
  disputeReason?: string | null;
  disputedAt?: string | null;
  reversalReason?: string | null;
  reversedAt?: string | null;
  createdAt: string;
  eTag?: string | null;
}

export interface CreateSettlementRequest {
  groupId?: string | null;
  payerUserId: string;
  recipientUserId: string;
  amountMinor: number;
  currency: string;
  settlementDate: string;
  paymentMethod: PaymentMethod;
  notes?: string | null;
  idempotencyKey?: string | null;
}

export interface CurrencyTotals {
  currency: string;
  totalOwedToUserMinor: number;
  totalUserOwesMinor: number;
  netBalanceMinor: number;
}

export interface FriendBalanceSummary {
  userId: string;
  displayName: string;
  email: string;
  profileImageUrl?: string | null;
  currency: string;
  netBalanceMinor: number;
}

export interface GroupBalanceSummary {
  groupId: string;
  groupName: string;
  currency: string;
  netBalanceMinor: number;
}

export interface UserBalancesOverview {
  totalsByCurrency: CurrencyTotals[];
  friendBalances: FriendBalanceSummary[];
  groupBalances: GroupBalanceSummary[];
  projectionRebuiltAt?: string | null;
}

export interface GroupMemberBalance {
  userId: string;
  displayName: string;
  email: string;
  paidMinor: number;
  shareMinor: number;
  settlementPaidMinor: number;
  settlementReceivedMinor: number;
  netBalanceMinor: number;
}

export interface PairwiseBalance {
  userAId: string;
  userAName: string;
  userBId: string;
  userBName: string;
  currency: string;
  netAmountMinor: number;
}

export interface SimplifiedDebt {
  fromUserId: string;
  fromUserName: string;
  toUserId: string;
  toUserName: string;
  currency: string;
  amountMinor: number;
}

export interface GroupCurrencyBalances {
  currency: string;
  memberBalances: GroupMemberBalance[];
  pairwiseBalances: PairwiseBalance[];
  simplifiedDebts: SimplifiedDebt[];
}

export interface GroupBalances {
  groupId: string;
  groupName: string;
  balancesByCurrency: GroupCurrencyBalances[];
}

export interface Dashboard {
  totalsByCurrency: CurrencyTotals[];
  friendBalances: FriendBalanceSummary[];
  groupBalances: GroupBalanceSummary[];
  recentExpenses: Expense[];
  recentSettlements: Settlement[];
  activeGroups: Group[];
}

export interface MonthlyReportRow {
  month: string;
  currency: string;
  expenseCount: number;
  totalSpentMinor: number;
  userShareMinor: number;
  userPaidMinor: number;
}

export interface CategoryReportRow {
  category: ExpenseCategory;
  currency: string;
  expenseCount: number;
  totalSpentMinor: number;
  userShareMinor: number;
}

export interface GroupReportRow {
  groupId: string;
  groupName: string;
  currency: string;
  expenseCount: number;
  totalSpentMinor: number;
  userShareMinor: number;
}

export interface ReportSummary {
  monthly: MonthlyReportRow[];
  categories: CategoryReportRow[];
  groups: GroupReportRow[];
  paidByMeTotals: CurrencyTotals[];
}

export interface GlobalSearchResult {
  expenses: Expense[];
  groups: Group[];
  friends: Friend[];
}

export interface AdminUser {
  id: string;
  email: string;
  displayName: string;
  role: UserRole;
  isActive: boolean;
  isSuspended: boolean;
  emailVerified: boolean;
  createdAt: string;
}

export interface AiStatus {
  configured: boolean;
  model: string;
  provider: string;
  message?: string | null;
}

export interface ParseAiExpenseRequest {
  input: string;
  defaultGroupId?: string | null;
  inputMode?: 'voice' | 'text';
}

export interface AiResolvedParticipant {
  userId: string;
  displayName: string;
  roleHint?: string | null;
}

export interface ParsedExpenseDraft {
  groupId?: string | null;
  groupName?: string | null;
  description: string;
  totalAmountMinor: number;
  currency: string;
  expenseDate: string;
  category: ExpenseCategory;
  notes?: string | null;
  splitMethod: SplitMethod;
  payers: ExpensePayerInput[];
  splits: ExpenseSplitInput[];
  confidence: number;
  assistantSummary: string;
  warnings: string[];
  matchedParticipants: AiResolvedParticipant[];
}
