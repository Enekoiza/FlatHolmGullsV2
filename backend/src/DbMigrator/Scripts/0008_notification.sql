CREATE TABLE IF NOT EXISTS `notification` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Type` varchar(40) NOT NULL,
  `MetalRing` varchar(20) NULL,
  `Ring` varchar(60) NULL,
  `SpotId` int NULL,
  `CreatedTs` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_Notification_CreatedTs` (`CreatedTs`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

-- One row per (notification, admin) once that admin has seen it. A notification
-- is "pending" for an admin while no matching row exists here.
CREATE TABLE IF NOT EXISTS `notificationread` (
  `NotificationId` int NOT NULL,
  `UserId` varchar(255) NOT NULL,
  `ReadTs` datetime(6) NOT NULL,
  PRIMARY KEY (`NotificationId`, `UserId`),
  CONSTRAINT `FK_NotificationRead_Notification` FOREIGN KEY (`NotificationId`)
    REFERENCES `notification` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
