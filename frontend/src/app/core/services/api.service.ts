import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AdminUser,
  AiStatus,
  AuditEvent,
  CreateExpenseRequest,
  CreateSettlementRequest,
  Dashboard,
  Expense,
  ExpenseCategory,
  ExpenseDetail,
  ExpenseSplitInput,
  Friend,
  FriendDetailBalance,
  FriendRequest,
  GlobalSearchResult,
  Group,
  GroupBalances,
  GroupCategory,
  GroupDetail,
  GroupMember,
  GroupMemberRole,
  GroupPermissions,
  PagedResult,
  ParseAiExpenseRequest,
  ParsedExpenseDraft,
  ReportSummary,
  Settlement,
  SettlementStatus,
  SplitMethod,
  SplitPreview,
  UpdateExpenseRequest,
  UserBalancesOverview,
  UserSummary,
} from '../models/api.models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  // Dashboard & Search
  getDashboard(params?: { fromDate?: string; toDate?: string; groupId?: string }): Observable<Dashboard> {
    let httpParams = new HttpParams();
    if (params?.fromDate) httpParams = httpParams.set('fromDate', params.fromDate);
    if (params?.toDate) httpParams = httpParams.set('toDate', params.toDate);
    if (params?.groupId) httpParams = httpParams.set('groupId', params.groupId);
    return this.http.get<Dashboard>('/api/dashboard', { params: httpParams });
  }

  searchAll(q: string): Observable<GlobalSearchResult> {
    return this.http.get<GlobalSearchResult>('/api/search', { params: { q } });
  }

  // Friends
  listFriends(): Observable<Friend[]> {
    return this.http.get<Friend[]>('/api/friends');
  }

  searchUsers(q: string): Observable<UserSummary[]> {
    return this.http.get<UserSummary[]>('/api/friends/search', { params: { q } });
  }

  listFriendRequests(): Observable<FriendRequest[]> {
    return this.http.get<FriendRequest[]>('/api/friend-requests');
  }

  sendFriendRequest(targetUserId: string): Observable<FriendRequest> {
    return this.http.post<FriendRequest>('/api/friend-requests', { targetUserId });
  }

  acceptFriendRequest(requestId: string): Observable<Friend> {
    return this.http.post<Friend>(`/api/friend-requests/${requestId}/accept`, {});
  }

  rejectFriendRequest(requestId: string): Observable<void> {
    return this.http.post<void>(`/api/friend-requests/${requestId}/reject`, {});
  }

  removeFriend(userId: string): Observable<void> {
    return this.http.delete<void>(`/api/friends/${userId}`);
  }

  getFriendBalance(userId: string): Observable<FriendDetailBalance> {
    return this.http.get<FriendDetailBalance>(`/api/friends/${userId}/balance`);
  }

  // Groups
  listGroups(includeArchived = true): Observable<Group[]> {
    return this.http.get<Group[]>('/api/groups', { params: { includeArchived } });
  }

  createGroup(payload: {
    name: string;
    description?: string | null;
    category: GroupCategory;
    defaultCurrency: string;
    initialMemberUserIds?: string[];
    permissions?: GroupPermissions;
  }): Observable<GroupDetail> {
    return this.http.post<GroupDetail>('/api/groups', payload);
  }

  getGroup(groupId: string): Observable<GroupDetail> {
    return this.http.get<GroupDetail>(`/api/groups/${groupId}`);
  }

  updateGroup(
    groupId: string,
    payload: {
      name: string;
      description?: string | null;
      imageUrl?: string | null;
      category: GroupCategory;
      defaultCurrency: string;
      permissions?: GroupPermissions;
    }
  ): Observable<GroupDetail> {
    return this.http.put<GroupDetail>(`/api/groups/${groupId}`, payload);
  }

  deleteGroup(groupId: string): Observable<void> {
    return this.http.delete<void>(`/api/groups/${groupId}`);
  }

  archiveGroup(groupId: string): Observable<GroupDetail> {
    return this.http.post<GroupDetail>(`/api/groups/${groupId}/archive`, {});
  }

  restoreGroup(groupId: string): Observable<GroupDetail> {
    return this.http.post<GroupDetail>(`/api/groups/${groupId}/restore`, {});
  }

  addGroupMember(groupId: string, userId: string, role: GroupMemberRole = 'Member'): Observable<GroupMember> {
    return this.http.post<GroupMember>(`/api/groups/${groupId}/members`, { userId, role });
  }

  updateMemberRole(groupId: string, userId: string, role: GroupMemberRole): Observable<GroupMember> {
    return this.http.put<GroupMember>(`/api/groups/${groupId}/members/${userId}/role`, { role });
  }

  removeGroupMember(groupId: string, userId: string): Observable<void> {
    return this.http.delete<void>(`/api/groups/${groupId}/members/${userId}`);
  }

  leaveGroup(groupId: string): Observable<void> {
    return this.http.post<void>(`/api/groups/${groupId}/leave`, {});
  }

  getGroupBalances(groupId: string): Observable<GroupBalances> {
    return this.http.get<GroupBalances>(`/api/groups/${groupId}/balances`);
  }

  getGroupActivity(groupId: string): Observable<AuditEvent[]> {
    return this.http.get<AuditEvent[]>(`/api/groups/${groupId}/activity`);
  }

  // Expenses
  previewSplit(totalAmountMinor: number, splitMethod: SplitMethod, splits: ExpenseSplitInput[]): Observable<SplitPreview> {
    return this.http.post<SplitPreview>('/api/expenses/preview-split', { totalAmountMinor, splitMethod, splits });
  }

  listExpenses(params?: {
    groupId?: string;
    friendUserId?: string;
    payerUserId?: string;
    participantUserId?: string;
    category?: ExpenseCategory;
    fromDate?: string;
    toDate?: string;
    search?: string;
    includeReversed?: boolean;
    pageSize?: number;
    continuationToken?: string;
  }): Observable<PagedResult<Expense>> {
    let httpParams = new HttpParams();
    if (params) {
      Object.entries(params).forEach(([k, v]) => {
        if (v !== undefined && v !== null && v !== '') {
          httpParams = httpParams.set(k, String(v));
        }
      });
    }
    return this.http.get<PagedResult<Expense>>('/api/expenses', { params: httpParams });
  }

  createExpense(payload: CreateExpenseRequest): Observable<Expense> {
    return this.http.post<Expense>('/api/expenses', payload);
  }

  getExpenseDetail(expenseId: string): Observable<ExpenseDetail> {
    return this.http.get<ExpenseDetail>(`/api/expenses/${expenseId}`);
  }

  updateExpense(expenseId: string, payload: UpdateExpenseRequest): Observable<Expense> {
    return this.http.put<Expense>(`/api/expenses/${expenseId}`, payload);
  }

  reverseExpense(expenseId: string, reason: string): Observable<Expense> {
    return this.http.post<Expense>(`/api/expenses/${expenseId}/reverse`, { reason });
  }

  // Balances & Settlements
  getMyBalances(): Observable<UserBalancesOverview> {
    return this.http.get<UserBalancesOverview>('/api/balances/me');
  }

  reconcileMyBalances(): Observable<unknown> {
    return this.http.post('/api/balances/me/reconcile', {});
  }

  listSettlements(params?: {
    groupId?: string;
    friendUserId?: string;
    status?: SettlementStatus;
    pageSize?: number;
    continuationToken?: string;
  }): Observable<PagedResult<Settlement>> {
    let httpParams = new HttpParams();
    if (params) {
      Object.entries(params).forEach(([k, v]) => {
        if (v !== undefined && v !== null && v !== '') {
          httpParams = httpParams.set(k, String(v));
        }
      });
    }
    return this.http.get<PagedResult<Settlement>>('/api/settlements', { params: httpParams });
  }

  createSettlement(payload: CreateSettlementRequest): Observable<Settlement> {
    return this.http.post<Settlement>('/api/settlements', payload);
  }

  confirmSettlement(settlementId: string): Observable<Settlement> {
    return this.http.post<Settlement>(`/api/settlements/${settlementId}/confirm`, {});
  }

  disputeSettlement(settlementId: string, reason: string): Observable<Settlement> {
    return this.http.post<Settlement>(`/api/settlements/${settlementId}/dispute`, { reason });
  }

  reverseSettlement(settlementId: string, reason: string): Observable<Settlement> {
    return this.http.post<Settlement>(`/api/settlements/${settlementId}/reverse`, { reason });
  }

  // Reports
  getReportSummary(params?: { fromDate?: string; toDate?: string; groupId?: string }): Observable<ReportSummary> {
    let httpParams = new HttpParams();
    if (params?.fromDate) httpParams = httpParams.set('fromDate', params.fromDate);
    if (params?.toDate) httpParams = httpParams.set('toDate', params.toDate);
    if (params?.groupId) httpParams = httpParams.set('groupId', params.groupId);
    return this.http.get<ReportSummary>('/api/reports/summary', { params: httpParams });
  }

  exportExpensesCsv(params?: { fromDate?: string; toDate?: string; groupId?: string }): Observable<Blob> {
    let httpParams = new HttpParams();
    if (params?.fromDate) httpParams = httpParams.set('fromDate', params.fromDate);
    if (params?.toDate) httpParams = httpParams.set('toDate', params.toDate);
    if (params?.groupId) httpParams = httpParams.set('groupId', params.groupId);
    return this.http.get('/api/reports/export', { params: httpParams, responseType: 'blob' });
  }

  // Admin
  adminListUsers(q?: string, pageSize = 25): Observable<PagedResult<AdminUser>> {
    let httpParams = new HttpParams().set('pageSize', pageSize);
    if (q) httpParams = httpParams.set('q', q);
    return this.http.get<PagedResult<AdminUser>>('/api/admin/users', { params: httpParams });
  }

  adminSetSuspension(userId: string, suspend: boolean, reason?: string): Observable<AdminUser> {
    return this.http.post<AdminUser>(`/api/admin/users/${userId}/suspension`, { suspend, reason });
  }

  adminListAuditEvents(aggregateType?: string, pageSize = 50): Observable<PagedResult<AuditEvent>> {
    let httpParams = new HttpParams().set('pageSize', pageSize);
    if (aggregateType) httpParams = httpParams.set('aggregateType', aggregateType);
    return this.http.get<PagedResult<AuditEvent>>('/api/admin/audit-events', { params: httpParams });
  }

  // AI Expense Assistant (Azure AI Foundry / Microsoft Agent Framework)
  getAiStatus(): Observable<AiStatus> {
    return this.http.get<AiStatus>('/api/ai/status');
  }

  parseAiExpense(payload: ParseAiExpenseRequest): Observable<ParsedExpenseDraft> {
    return this.http.post<ParsedExpenseDraft>('/api/ai/expenses/parse', payload);
  }
}
