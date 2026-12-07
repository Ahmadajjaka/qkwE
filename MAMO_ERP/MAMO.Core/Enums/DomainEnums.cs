namespace MAMO.Core.Enums;

public enum UserRole
{
    MainAdmin = 1,
    Manager = 2,
    Cashier = 3,
    Accountant = 4,
    Warehouse = 5
}

public enum PermissionModule
{
    Dashboard = 1,
    ProductsAndInventory = 2,
    SalesAndPos = 3,
    Purchases = 4,
    CustomersAndDebts = 5,
    Suppliers = 6,
    Expenses = 7,
    OwnerWithdrawals = 8,
    Cashbox = 9,
    Reports = 10,
    EmployeesAndPermissions = 11,
    DevicesAndPairing = 12,
    NetworkAndHotspot = 13,
    Backups = 14
}

public enum DeviceConnectionStatus
{
    Connected = 1,
    Reconnecting = 2,
    Disconnected = 3
}

public enum DevicePlatformType
{
    WindowsDesktop = 1,
    AndroidPhone = 2,
    AndroidTablet = 3
}

public enum PaymentMethod
{
    Cash = 1,
    Credit = 2,
    Partial = 3
}

public enum InvoiceStatus
{
    Posted = 1,
    Reversed = 2,
    Returned = 3
}

public enum CashboxTransactionType
{
    OpeningBalance = 1,
    Receipt = 2,
    Payment = 3,
    TransferIn = 4,
    TransferOut = 5,
    ShiftCloseAdjustment = 6
}

public enum LocalServerState
{
    Stopped = 0,
    Starting = 1,
    Running = 2,
    Faulted = 3
}

public enum HotspotAvailabilityState
{
    Unknown = 0,
    Inactive = 1,
    Starting = 2,
    Active = 3,
    UnsupportedHardware = 4,
    RequiresAdminOrPermission = 5,
    Failed = 6
}
