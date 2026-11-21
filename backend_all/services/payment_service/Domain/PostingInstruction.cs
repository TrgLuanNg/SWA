namespace PaymentService.Domain;

public record PostingInstruction(string AccountNumber, decimal Amount, string Direction);
