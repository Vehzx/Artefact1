// anything the player can press interact on
public interface IInteractable
{
    // on screen prompt
    string Prompt { get; }

    void Interact(PlayerInteractor interactor);
}
