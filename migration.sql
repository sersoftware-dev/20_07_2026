IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE [Categories] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(max) NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [Commissions] (
    [Id] int NOT NULL IDENTITY,
    [CommissionAmount] decimal(18,2) NOT NULL,
    [AlpaslanGetirBasketAmount] decimal(18,2) NOT NULL,
    [AlpaslanGetirDeliveryFeePerc] float NOT NULL,
    [StartDate] datetime2 NOT NULL,
    [EndDate] datetime2 NOT NULL,
    [Deleted] bit NOT NULL,
    [CreateDate] datetime2 NULL,
    [CreateUser] int NULL,
    CONSTRAINT [PK_Commissions] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [Customers] (
    [Id] int NOT NULL IDENTITY,
    [FullName] nvarchar(max) NULL,
    [MobilePhone] nvarchar(max) NULL,
    [Status] bit NOT NULL,
    [CreatedDate] datetime2 NOT NULL,
    CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [OrderStatus] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(max) NULL,
    CONSTRAINT [PK_OrderStatus] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [paymentMethods] (
    [ID] int NOT NULL IDENTITY,
    [Name] nvarchar(max) NULL,
    [Deleted] bit NOT NULL,
    CONSTRAINT [PK_paymentMethods] PRIMARY KEY ([ID])
);
GO

CREATE TABLE [Province] (
    [id] int NOT NULL IDENTITY,
    [name] nvarchar(max) NULL,
    CONSTRAINT [PK_Province] PRIMARY KEY ([id])
);
GO

CREATE TABLE [District] (
    [id] int NOT NULL IDENTITY,
    [name] nvarchar(max) NULL,
    [province_id] int NOT NULL,
    CONSTRAINT [PK_District] PRIMARY KEY ([id]),
    CONSTRAINT [FK_District_Province_province_id] FOREIGN KEY ([province_id]) REFERENCES [Province] ([id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Neighborhood] (
    [id] int NOT NULL IDENTITY,
    [name] nvarchar(max) NULL,
    [province_id] int NOT NULL,
    [district_id] int NOT NULL,
    CONSTRAINT [PK_Neighborhood] PRIMARY KEY ([id]),
    CONSTRAINT [FK_Neighborhood_District_district_id] FOREIGN KEY ([district_id]) REFERENCES [District] ([id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Restaurants2] (
    [Id] int NOT NULL IDENTITY,
    [RestaurantName] nvarchar(max) NULL,
    [Phone] nvarchar(max) NULL,
    [RestaurantAddress] nvarchar(max) NULL,
    [CuisineType] int NOT NULL,
    [InvoiceProvinceId] int NULL,
    [InvoiceDistrictId] int NULL,
    [InvoiceNeighborhoodId] int NULL,
    [Deleted] bit NOT NULL,
    CONSTRAINT [PK_Restaurants2] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Restaurants2_Categories_CuisineType] FOREIGN KEY ([CuisineType]) REFERENCES [Categories] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Restaurants2_District_InvoiceDistrictId] FOREIGN KEY ([InvoiceDistrictId]) REFERENCES [District] ([id]),
    CONSTRAINT [FK_Restaurants2_Province_InvoiceProvinceId] FOREIGN KEY ([InvoiceProvinceId]) REFERENCES [Province] ([id])
);
GO

CREATE TABLE [CustomerAddresses] (
    [Id] int NOT NULL IDENTITY,
    [CustomerId] int NOT NULL,
    [ProvinceId] int NOT NULL,
    [DistrictId] int NOT NULL,
    [NeighborhoodId] int NOT NULL,
    [AddressDetail] nvarchar(max) NOT NULL,
    [StreetName] nvarchar(max) NOT NULL,
    [AddressTitle] nvarchar(max) NOT NULL,
    [AvenueName] nvarchar(max) NULL,
    [BuildingNo] nvarchar(max) NULL,
    [FloorNo] nvarchar(max) NULL,
    [ApartmentNo] nvarchar(max) NULL,
    [Latitude] float NULL,
    [Longitude] float NULL,
    [IsDefault] bit NOT NULL,
    [Status] bit NOT NULL,
    [CustomerNote] nvarchar(max) NULL,
    [Company] nvarchar(max) NULL,
    [CreatedDate] datetime2 NOT NULL,
    [UpdatedDate] datetime2 NOT NULL,
    CONSTRAINT [PK_CustomerAddresses] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CustomerAddresses_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CustomerAddresses_District_DistrictId] FOREIGN KEY ([DistrictId]) REFERENCES [District] ([id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CustomerAddresses_Neighborhood_NeighborhoodId] FOREIGN KEY ([NeighborhoodId]) REFERENCES [Neighborhood] ([id]) ON DELETE CASCADE,
    CONSTRAINT [FK_CustomerAddresses_Province_ProvinceId] FOREIGN KEY ([ProvinceId]) REFERENCES [Province] ([id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Menus] (
    [Id] int NOT NULL IDENTITY,
    [RestaurantId] int NOT NULL,
    [MenuName] nvarchar(max) NULL,
    [Description] nvarchar(max) NULL,
    [LogoPath] nvarchar(max) NULL,
    [IsActive] bit NOT NULL,
    [Deleted] bit NOT NULL,
    [CreateUser] int NOT NULL,
    [CreateDate] datetime2 NOT NULL,
    [CategoryId] int NULL,
    CONSTRAINT [PK_Menus] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Menus_Restaurants2_RestaurantId] FOREIGN KEY ([RestaurantId]) REFERENCES [Restaurants2] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [RestaurantNeighborhoods] (
    [Id] int NOT NULL IDENTITY,
    [RestaurantId] int NOT NULL,
    [NeighborhoodId] int NOT NULL,
    [IsActive] bit NOT NULL,
    [MinBasketAmount] decimal(18,2) NOT NULL,
    [CreateDate] datetime2 NOT NULL,
    CONSTRAINT [PK_RestaurantNeighborhoods] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RestaurantNeighborhoods_Neighborhood_NeighborhoodId] FOREIGN KEY ([NeighborhoodId]) REFERENCES [Neighborhood] ([id]) ON DELETE CASCADE,
    CONSTRAINT [FK_RestaurantNeighborhoods_Restaurants2_RestaurantId] FOREIGN KEY ([RestaurantId]) REFERENCES [Restaurants2] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Orders] (
    [Id] int NOT NULL IDENTITY,
    [CustomerId] int NOT NULL,
    [CustomerAddressId] int NULL,
    [RestaurantId] int NOT NULL,
    [PaymentMethodId] int NOT NULL,
    [OrderStatusId] int NOT NULL,
    [TotalPrice] decimal(18,2) NOT NULL,
    [Status] nvarchar(max) NULL,
    [CustomerNote] nvarchar(max) NULL,
    [CommissionAmount] decimal(18,2) NULL,
    [CreatedDate] datetime2 NOT NULL,
    CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Orders_CustomerAddresses_CustomerAddressId] FOREIGN KEY ([CustomerAddressId]) REFERENCES [CustomerAddresses] ([Id]),
    CONSTRAINT [FK_Orders_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Orders_Restaurants2_RestaurantId] FOREIGN KEY ([RestaurantId]) REFERENCES [Restaurants2] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Orders_paymentMethods_PaymentMethodId] FOREIGN KEY ([PaymentMethodId]) REFERENCES [paymentMethods] ([ID]) ON DELETE CASCADE
);
GO

CREATE TABLE [MenuOptionGroups] (
    [Id] int NOT NULL IDENTITY,
    [MenuId] int NOT NULL,
    [GroupName] nvarchar(max) NOT NULL,
    [IsRequired] bit NOT NULL,
    [MinSelection] int NOT NULL,
    [MaxSelection] int NOT NULL,
    [AllowMultipleSelection] bit NOT NULL,
    [DisplayOrder] int NOT NULL,
    CONSTRAINT [PK_MenuOptionGroups] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_MenuOptionGroups_Menus_MenuId] FOREIGN KEY ([MenuId]) REFERENCES [Menus] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [Prices] (
    [Id] int NOT NULL IDENTITY,
    [MenuId] int NOT NULL,
    [CreateUser] int NOT NULL,
    [CreateDate] datetime2 NOT NULL,
    [Price] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_Prices] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Prices_Menus_MenuId] FOREIGN KEY ([MenuId]) REFERENCES [Menus] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [OrderHistoryStatus] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [Status] int NOT NULL,
    [Date] datetime2 NOT NULL,
    CONSTRAINT [PK_OrderHistoryStatus] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrderHistoryStatus_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [OrderItems] (
    [Id] int NOT NULL IDENTITY,
    [OrderId] int NOT NULL,
    [MenuId] int NOT NULL,
    [Quantity] int NOT NULL,
    [Price] decimal(18,2) NOT NULL,
    [Notes] nvarchar(max) NULL,
    CONSTRAINT [PK_OrderItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrderItems_Menus_MenuId] FOREIGN KEY ([MenuId]) REFERENCES [Menus] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [MenuOptions] (
    [Id] int NOT NULL IDENTITY,
    [MenuOptionGroupId] int NOT NULL,
    [OptionName] nvarchar(max) NULL,
    [PriceAdjustment] decimal(18,2) NOT NULL,
    [IsDefault] bit NOT NULL,
    [DisplayOrder] int NOT NULL,
    CONSTRAINT [PK_MenuOptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_MenuOptions_MenuOptionGroups_MenuOptionGroupId] FOREIGN KEY ([MenuOptionGroupId]) REFERENCES [MenuOptionGroups] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [OrderItemOptions] (
    [Id] int NOT NULL IDENTITY,
    [OrderItemId] int NOT NULL,
    [MenuOptionId] int NOT NULL,
    [OptionName] nvarchar(max) NULL,
    [PriceAdjustment] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_OrderItemOptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrderItemOptions_MenuOptions_MenuOptionId] FOREIGN KEY ([MenuOptionId]) REFERENCES [MenuOptions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_OrderItemOptions_OrderItems_OrderItemId] FOREIGN KEY ([OrderItemId]) REFERENCES [OrderItems] ([Id]) ON DELETE CASCADE
);
GO

CREATE INDEX [IX_CustomerAddresses_CustomerId] ON [CustomerAddresses] ([CustomerId]);
GO

CREATE INDEX [IX_CustomerAddresses_DistrictId] ON [CustomerAddresses] ([DistrictId]);
GO

CREATE INDEX [IX_CustomerAddresses_NeighborhoodId] ON [CustomerAddresses] ([NeighborhoodId]);
GO

CREATE INDEX [IX_CustomerAddresses_ProvinceId] ON [CustomerAddresses] ([ProvinceId]);
GO

CREATE INDEX [IX_District_province_id] ON [District] ([province_id]);
GO

CREATE INDEX [IX_MenuOptionGroups_MenuId] ON [MenuOptionGroups] ([MenuId]);
GO

CREATE INDEX [IX_MenuOptions_MenuOptionGroupId] ON [MenuOptions] ([MenuOptionGroupId]);
GO

CREATE INDEX [IX_Menus_RestaurantId] ON [Menus] ([RestaurantId]);
GO

CREATE INDEX [IX_Neighborhood_district_id] ON [Neighborhood] ([district_id]);
GO

CREATE INDEX [IX_OrderHistoryStatus_OrderId] ON [OrderHistoryStatus] ([OrderId]);
GO

CREATE INDEX [IX_OrderItemOptions_MenuOptionId] ON [OrderItemOptions] ([MenuOptionId]);
GO

CREATE INDEX [IX_OrderItemOptions_OrderItemId] ON [OrderItemOptions] ([OrderItemId]);
GO

CREATE INDEX [IX_OrderItems_MenuId] ON [OrderItems] ([MenuId]);
GO

CREATE INDEX [IX_OrderItems_OrderId] ON [OrderItems] ([OrderId]);
GO

CREATE INDEX [IX_Orders_CustomerAddressId] ON [Orders] ([CustomerAddressId]);
GO

CREATE INDEX [IX_Orders_CustomerId] ON [Orders] ([CustomerId]);
GO

CREATE INDEX [IX_Orders_PaymentMethodId] ON [Orders] ([PaymentMethodId]);
GO

CREATE INDEX [IX_Orders_RestaurantId] ON [Orders] ([RestaurantId]);
GO

CREATE INDEX [IX_Prices_MenuId] ON [Prices] ([MenuId]);
GO

CREATE INDEX [IX_RestaurantNeighborhoods_NeighborhoodId] ON [RestaurantNeighborhoods] ([NeighborhoodId]);
GO

CREATE INDEX [IX_RestaurantNeighborhoods_RestaurantId] ON [RestaurantNeighborhoods] ([RestaurantId]);
GO

CREATE INDEX [IX_Restaurants2_CuisineType] ON [Restaurants2] ([CuisineType]);
GO

CREATE INDEX [IX_Restaurants2_InvoiceDistrictId] ON [Restaurants2] ([InvoiceDistrictId]);
GO

CREATE INDEX [IX_Restaurants2_InvoiceProvinceId] ON [Restaurants2] ([InvoiceProvinceId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260628210809_InitialCreate', N'8.0.0');
GO

COMMIT;
GO

