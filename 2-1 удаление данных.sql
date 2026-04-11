-- Удаление результатов анализов, равных 0 (лаборант поставил заглушку), за май 2026 года

USE [Norbit DB]
GO

DELETE FROM [dbo].[analyses]
    WHERE analysis_result = 0 
    AND analysis_date >= '2026-05-01' 
    AND analysis_date <= '2026-05-31';
GO


