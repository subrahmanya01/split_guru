namespace SplitGuru.Domain.Enums;

public enum UserRole
{
    User = 0,
    SystemAdmin = 1
}

public enum FriendshipStatus
{
    Pending = 0,
    Accepted = 1,
    Rejected = 2,
    Removed = 3
}

public enum FriendshipDirection
{
    Incoming = 0,
    Outgoing = 1
}

public enum GroupCategory
{
    Trip = 0,
    Home = 1,
    Couple = 2,
    Office = 3,
    Friends = 4,
    Other = 5
}

public enum GroupMemberRole
{
    Member = 0,
    Admin = 1,
    Owner = 2
}

public enum GroupMemberStatus
{
    Invited = 0,
    Active = 1,
    Left = 2,
    Removed = 3
}

public enum ExpenseCategory
{
    Food = 0,
    Groceries = 1,
    Rent = 2,
    Utilities = 3,
    Travel = 4,
    Transport = 5,
    Hotel = 6,
    Shopping = 7,
    Entertainment = 8,
    Healthcare = 9,
    Education = 10,
    Other = 11
}

public enum SplitMethod
{
    Equal = 0,
    Exact = 1,
    Percentage = 2,
    Ratio = 3
}

public enum ExpenseStatus
{
    Active = 0,
    Reversed = 1
}

public enum PaymentMethod
{
    Cash = 0,
    UPI = 1,
    BankTransfer = 2,
    Other = 3
}

public enum SettlementStatus
{
    Recorded = 0,
    Confirmed = 1,
    Disputed = 2,
    Reversed = 3
}
